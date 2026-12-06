using RepoWorkshop.Issues.GitHub;
using RepoWorkshop.Models;
using RepoWorkshop.Services;

namespace RepoWorkshop.Tests;

/// <summary>Parsing <c>git remote -v</c> and <c>git credential fill</c> output.</summary>
public class RemoteAndCredentialParsingTests {
    /// <summary>Fetch URLs only, with origin first.</summary>
    [Fact]
    public void ParsesRemoteUrls() {
        string output = "upstream\thttps://github.com/a/b.git (fetch)\nupstream\thttps://github.com/a/b.git (push)\n" +
                        "origin\tgit@github.com:me/b.git (fetch)\norigin\tgit@github.com:me/b.git (push)\n";

        IReadOnlyList<GitRemote> remotes = GitService.ParseRemoteUrls(output);

        Assert.Equal([new GitRemote("origin", "git@github.com:me/b.git"), new GitRemote("upstream", "https://github.com/a/b.git")], remotes);
    }

    /// <summary>The password line is found; missing or empty ones give null.</summary>
    [Fact]
    public void ParsesCredentialPassword() {
        Assert.Equal("gho_abc", GitHubCredentials.ParsePassword("protocol=https\r\nhost=github.com\r\nusername=me\r\npassword=gho_abc\r\n"));
        Assert.Null(GitHubCredentials.ParsePassword("protocol=https\nhost=github.com\n"));
        Assert.Null(GitHubCredentials.ParsePassword("password=\n"));
    }
}
