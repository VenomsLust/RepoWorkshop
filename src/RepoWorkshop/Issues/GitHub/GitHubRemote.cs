using System;
using System.Text.RegularExpressions;

namespace RepoWorkshop.Issues.GitHub;

/// <summary>A GitHub repository identified from a git remote URL.</summary>
/// <param name="Host">The server, e.g. "github.com" (or a GitHub Enterprise host).</param>
/// <param name="Owner">The user or organization.</param>
/// <param name="Name">The repository name, without ".git".</param>
public sealed partial record GitHubRemote(string Host, string Owner, string Name) {
    /// <summary>The public GitHub server.</summary>
    public const string GitHubCom = "github.com";

    /// <summary>"owner/name".</summary>
    public string FullName => $"{Owner}/{Name}";

    /// <summary>The REST API's base address (with a trailing slash).</summary>
    public string ApiBase => string.Equals(Host, GitHubCom, StringComparison.OrdinalIgnoreCase)
        ? "https://api.github.com/"
        : $"https://{Host}/api/v3/";

    /// <summary>The repository's web page.</summary>
    public string WebUrl => $"https://{Host}/{Owner}/{Name}";

    /// <summary>
    /// Parses https (<c>https://github.com/o/r.git</c>), ssh (<c>ssh://git@github.com/o/r.git</c>) and
    /// scp-style (<c>git@github.com:o/r.git</c>) remote URLs; returns null for anything else.
    /// </summary>
    public static GitHubRemote? TryParse(string url) {
        url = url.Trim();
        string? host;
        string path;
        if (url.Contains("://", StringComparison.Ordinal)) {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("https" or "http" or "ssh" or "git")) {
                return null;
            }
            host = uri.Host;
            path = uri.AbsolutePath;
        } else {
            Match m = ScpUrl().Match(url);
            if (!m.Success) {
                return null;
            }
            host = m.Groups["host"].Value;
            path = m.Groups["path"].Value;
        }

        string[] parts = path.Trim('/').Split('/');
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0) {
            return null;
        }
        string name = parts[1].EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? parts[1][..^4] : parts[1];
        return name.Length == 0 ? null : new GitHubRemote(host.ToLowerInvariant(), parts[0], name);
    }

    /// <summary>scp-style "[user@]host:path".</summary>
    [GeneratedRegex(@"^(?:[^@/:]+@)?(?<host>[^@/:]+):(?<path>[^\\]+)$")]
    private static partial Regex ScpUrl();
}
