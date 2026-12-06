using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RepoWorkshop.Models;

namespace RepoWorkshop.Services;

/// <summary>
/// Lists, adds and removes GitHub accounts through Git Credential Manager, the credential helper
/// that git itself uses, so a sign-in here is what fetch, pull and push use. The sign-in happens
/// in GCM's own window and GitHub's web page; this app never sees a password or token.
/// </summary>
public sealed class GitHubAccountService {
    /// <summary>Phrases in git's output that mean the remote wanted credentials it didn't get.</summary>
    private static readonly string[] AuthFailureMarkers = [
        "Authentication failed",
        "could not read Username",
        "could not read Password",
        "terminal prompts disabled",
        "Invalid username or password",
        "Missing or invalid credentials",
        "The requested URL returned error: 401",
        "The requested URL returned error: 403",
    ];

    /// <summary>git's output encoding (UTF-8 without BOM).</summary>
    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Receives the commands run and their outcome.</summary>
    private readonly LogService _log;

    /// <summary>Creates the service, logging sign-ins and sign-outs to <paramref name="log"/>.</summary>
    public GitHubAccountService(LogService log) {
        _log = log;
    }

    /// <summary>The GitHub accounts GCM knows, or null when Git Credential Manager isn't available.</summary>
    public async Task<IReadOnlyList<string>?> ListAccountsAsync() {
        GitResult result = await RunAsync(["github", "list"]).ConfigureAwait(false);
        return result.Success ? ParseAccounts(result.StdOut) : null;
    }

    /// <summary>Opens GCM's GitHub sign-in (browser or device code) and waits for the user to finish.</summary>
    public async Task<GitResult> SignInAsync() {
        _log.Command("git credential-manager github login");
        GitResult result = await RunAsync(["github", "login"]).ConfigureAwait(false);
        if (result.Success) {
            _log.Info("Signed in to GitHub.");
        } else {
            _log.Error(result.Message.Length > 0 ? result.Message : $"GitHub sign-in exited with code {result.ExitCode}");
        }
        return result;
    }

    /// <summary>Removes <paramref name="account"/>'s stored GitHub credentials.</summary>
    public async Task<GitResult> SignOutAsync(string account) {
        _log.Command($"git credential-manager github logout {account}");
        GitResult result = await RunAsync(["github", "logout", account]).ConfigureAwait(false);
        if (result.Success) {
            _log.Info($"Signed out of GitHub account {account}.");
        } else {
            _log.Error(result.Message.Length > 0 ? result.Message : $"GitHub sign-out exited with code {result.ExitCode}");
        }
        return result;
    }

    /// <summary>Whether a failed fetch, pull or push failed because the remote needed (better) credentials.</summary>
    public static bool IsAuthenticationFailure(GitResult result) =>
        !result.Success && AuthFailureMarkers.Any(m => result.Message.Contains(m, StringComparison.OrdinalIgnoreCase));

    /// <summary>Parses <c>github list</c> output: one account name per line.</summary>
    internal static IReadOnlyList<string> ParseAccounts(string output) =>
        output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Runs <c>git credential-manager</c> with the given arguments.</summary>
    private static async Task<GitResult> RunAsync(IReadOnlyList<string> args) {
        ProcessStartInfo psi = new("git") {
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        psi.ArgumentList.Add("credential-manager");
        foreach (string arg in args) {
            psi.ArgumentList.Add(arg);
        }

        try {
            using Process process = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start git.");
            process.StandardInput.Close();
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync().ConfigureAwait(false);
            return new GitResult(process.ExitCode, await stdout.ConfigureAwait(false), await stderr.ConfigureAwait(false));
        } catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) {
            return new GitResult(-1, "", "Could not run Git Credential Manager. Make sure Git for Windows is installed and on PATH.");
        }
    }
}
