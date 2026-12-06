using RepoWorkshop.Models;
using RepoWorkshop.Services;

namespace RepoWorkshop.Tests;

/// <summary>Recognizing authentication failures and parsing Git Credential Manager's account list.</summary>
public class GitHubAccountServiceTests {
    /// <summary>git's messages for a remote that wanted credentials count as authentication failures.</summary>
    [Theory]
    [InlineData("remote: Invalid username or token.\nfatal: Authentication failed for 'https://github.com/o/r.git/'")]
    [InlineData("fatal: could not read Username for 'https://github.com': terminal prompts disabled")]
    [InlineData("fatal: unable to access 'https://github.com/o/r.git/': The requested URL returned error: 403")]
    public void RecognizesAuthenticationFailures(string stderr) {
        Assert.True(GitHubAccountService.IsAuthenticationFailure(new GitResult(128, "", stderr)));
    }

    /// <summary>Other failures, and successes, are not authentication failures.</summary>
    [Theory]
    [InlineData(128, "fatal: unable to access 'https://github.com/o/r.git/': Could not resolve host: github.com")]
    [InlineData(1, "fatal: Not possible to fast-forward, aborting.")]
    [InlineData(0, "Authentication failed")]
    public void IgnoresOtherResults(int exitCode, string stderr) {
        Assert.False(GitHubAccountService.IsAuthenticationFailure(new GitResult(exitCode, "", stderr)));
    }

    /// <summary>One account per line; blank lines and surrounding whitespace are dropped.</summary>
    [Fact]
    public void ParsesAccountList() {
        Assert.Equal(["octocat", "hubot"], GitHubAccountService.ParseAccounts("octocat\r\n  hubot \n\n"));
        Assert.Empty(GitHubAccountService.ParseAccounts(""));
    }
}
