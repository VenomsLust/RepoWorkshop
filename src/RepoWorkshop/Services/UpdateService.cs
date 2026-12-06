using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace RepoWorkshop.Services;

/// <summary>Finds the latest Repo Workshop release on GitHub, and downloads and starts its installer.</summary>
public sealed class UpdateService {
    /// <summary>The GitHub repository releases are published from.</summary>
    public const string Repository = "VenomsLust/RepoWorkshop";

    /// <summary>The installer asset's file name ends with this.</summary>
    private const string InstallerSuffix = "-setup.exe";

    /// <summary>The digest prefix GitHub uses for SHA-256 asset digests.</summary>
    private const string Sha256Prefix = "sha256:";

    /// <summary>GitHub's latest-release endpoint (drafts and pre-releases are excluded).</summary>
    private static readonly Uri LatestReleaseUri = new($"https://api.github.com/repos/{Repository}/releases/latest");

    /// <summary>How long to wait for the latest-release query.</summary>
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(20);

    /// <summary>Shared HTTP client.</summary>
    private static readonly HttpClient Http = CreateClient();

    /// <summary>The releases page, used when a release doesn't name its own.</summary>
    public static string ReleasesUrl => $"https://github.com/{Repository}/releases";

    /// <summary>
    /// Returns the latest published release, or null when there is none.
    /// Throws <see cref="HttpRequestException"/> or <see cref="OperationCanceledException"/> when GitHub can't be reached.
    /// </summary>
    public async Task<UpdateInfo?> GetLatestReleaseAsync(CancellationToken ct = default) {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(QueryTimeout);
        using HttpRequestMessage request = new(HttpMethod.Get, LatestReleaseUri);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        using HttpResponseMessage response = await Http.SendAsync(request, timeout.Token);
        if (response.StatusCode == HttpStatusCode.NotFound) {
            return null;
        }
        if (!response.IsSuccessStatusCode) {
            throw new HttpRequestException($"GitHub answered {(int)response.StatusCode} {response.ReasonPhrase}.", null, response.StatusCode);
        }
        return ParseRelease(JsonNode.Parse(await response.Content.ReadAsStringAsync(timeout.Token)));
    }

    /// <summary>
    /// Downloads the release's installer to a temporary folder and checks its size and SHA-256 digest.
    /// Returns the installer's path. <paramref name="progress"/> receives the fraction downloaded (0 to 1).
    /// </summary>
    public async Task<string> DownloadInstallerAsync(UpdateInfo update, IProgress<double>? progress, CancellationToken ct = default) {
        if (update.InstallerName is null || update.InstallerUrl is null) {
            throw new InvalidOperationException($"Release {update.VersionText} has no installer.");
        }
        string folder = Path.Combine(Path.GetTempPath(), "RepoWorkshop-update");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, Path.GetFileName(update.InstallerName));

        using HttpRequestMessage request = new(HttpMethod.Get, update.InstallerUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
        using HttpResponseMessage response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        long total = response.Content.Headers.ContentLength ?? update.InstallerSize;

        long written = 0;
        using IncrementalHash sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (Stream source = await response.Content.ReadAsStreamAsync(ct)) {
            await using FileStream target = File.Create(path);
            byte[] buffer = new byte[81920];
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0) {
                await target.WriteAsync(buffer.AsMemory(0, read), ct);
                sha256.AppendData(buffer, 0, read);
                written += read;
                if (total > 0) {
                    progress?.Report(Math.Min(1.0, (double)written / total));
                }
            }
        }

        string digest = Convert.ToHexStringLower(sha256.GetHashAndReset());
        if (update.InstallerSize > 0 && written != update.InstallerSize) {
            File.Delete(path);
            throw new InvalidDataException(
                $"The download was incomplete ({written:N0} of {update.InstallerSize:N0} bytes). Try again.");
        }
        if (update.InstallerSha256 is not null && digest != update.InstallerSha256) {
            File.Delete(path);
            throw new InvalidDataException("The downloaded installer doesn't match the release's SHA-256 digest.");
        }
        return path;
    }

    /// <summary>Starts a downloaded installer.</summary>
    public static void StartInstaller(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();

    /// <summary>Opens a web page in the default browser.</summary>
    public static void OpenInBrowser(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();

    /// <summary>
    /// Reads a GitHub release object. Returns null when it has no usable version tag. The installer is the asset
    /// named "*-setup.exe"; one that isn't served over HTTPS from github.com is ignored.
    /// </summary>
    internal static UpdateInfo? ParseRelease(JsonNode? release) {
        if (release is not JsonObject || !AppVersion.TryParse(Text(release["tag_name"]), out Version? version)) {
            return null;
        }
        string releaseUrl = Text(release["html_url"]) ?? ReleasesUrl;

        JsonObject? installer = (release["assets"] as JsonArray)?.OfType<JsonObject>()
            .FirstOrDefault(a => Text(a["name"])?.EndsWith(InstallerSuffix, StringComparison.OrdinalIgnoreCase) == true);
        string? name = installer is null ? null : Text(installer["name"]);
        Uri? url = installer is not null && Uri.TryCreate(Text(installer["browser_download_url"]), UriKind.Absolute, out Uri? u)
            && u.Scheme == Uri.UriSchemeHttps && u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            ? u
            : null;
        long size = installer?["size"] is JsonValue sizeValue && sizeValue.TryGetValue(out long bytes) ? bytes : 0;
        string? digest = Text(installer?["digest"]);
        string? sha256 = digest is not null && digest.StartsWith(Sha256Prefix, StringComparison.OrdinalIgnoreCase)
            ? digest[Sha256Prefix.Length..].ToLowerInvariant()
            : null;

        return url is null
            ? new UpdateInfo(version, releaseUrl, null, null, 0, null)
            : new UpdateInfo(version, releaseUrl, name, url, size, sha256);
    }

    /// <summary>A JSON string value, or null.</summary>
    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    /// <summary>Creates the HTTP client (GitHub requires a User-Agent).</summary>
    private static HttpClient CreateClient() {
        HttpClient client = new() { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RepoWorkshop", AppVersion.Text));
        return client;
    }
}
