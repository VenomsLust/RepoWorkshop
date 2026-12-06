using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RepoWorkshop.Services;

namespace RepoWorkshop.Issues.GitHub;

/// <summary>
/// Gets GitHub tokens from Git Credential Manager (the sign-ins under Settings &gt; GitHub), without
/// ever prompting: a repository is read with whichever signed-in account has access to it.
/// Tokens stay in memory and are never logged.
/// </summary>
public sealed class GitHubCredentials {
    /// <summary>How long to wait for <c>git credential fill</c>.</summary>
    private static readonly TimeSpan FillTimeout = TimeSpan.FromSeconds(20);

    /// <summary>Lists the signed-in accounts.</summary>
    private readonly GitHubAccountService _accounts;

    /// <summary>Creates the lookup over the accounts GCM knows.</summary>
    public GitHubCredentials(GitHubAccountService accounts) {
        _accounts = accounts;
    }

    /// <summary>A token for each signed-in account on <paramref name="host"/> that GCM has one for.</summary>
    public async Task<IReadOnlyList<(string Account, string Token)>> GetTokensAsync(string host, CancellationToken ct) {
        List<(string, string)> tokens = [];
        IReadOnlyList<string> accounts = await _accounts.ListAccountsAsync() ?? [];
        foreach (string account in accounts) {
            string? token = await FillAsync(host, account, ct);
            if (token is not null) {
                tokens.Add((account, token));
            }
        }
        return tokens;
    }

    /// <summary>The <c>password=</c> value from <c>git credential fill</c> output, or null.</summary>
    internal static string? ParsePassword(string output) {
        foreach (string line in output.Split('\n')) {
            string trimmed = line.TrimEnd('\r');
            if (trimmed.StartsWith("password=", StringComparison.Ordinal) && trimmed.Length > "password=".Length) {
                return trimmed["password=".Length..];
            }
        }
        return null;
    }

    /// <summary>Asks git's credential helper for a stored credential, never showing a prompt.</summary>
    private static async Task<string?> FillAsync(string host, string username, CancellationToken ct) {
        ProcessStartInfo psi = new("git") {
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        psi.ArgumentList.Add("credential");
        psi.ArgumentList.Add("fill");
        psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
        psi.Environment["GCM_INTERACTIVE"] = "never";

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(FillTimeout);
        try {
            using Process process = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start git.");
            await using (StreamWriter stdin = process.StandardInput) {
                stdin.NewLine = "\n";
                await stdin.WriteLineAsync($"protocol=https\nhost={host}\nusername={username}\n");
            }
            Task<string> stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            Task<string> stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            try {
                await process.WaitForExitAsync(timeout.Token);
            } catch (OperationCanceledException) {
                process.Kill(entireProcessTree: true);
                throw;
            }
            await stderr;
            return process.ExitCode == 0 ? ParsePassword(await stdout) : null;
        } catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException
                                         || (ex is OperationCanceledException && !ct.IsCancellationRequested)) {
            return null;
        }
    }
}
