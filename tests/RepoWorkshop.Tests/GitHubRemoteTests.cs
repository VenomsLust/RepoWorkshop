using RepoWorkshop.Issues.GitHub;

namespace RepoWorkshop.Tests;

/// <summary>Recognizing GitHub repositories from git remote URLs.</summary>
public class GitHubRemoteTests {
    /// <summary>https, ssh and scp-style URLs, with or without ".git" and a user name.</summary>
    [Theory]
    [InlineData("https://github.com/VenomsLust/RepoWorkshop.git")]
    [InlineData("https://github.com/VenomsLust/RepoWorkshop")]
    [InlineData("https://someone@github.com/VenomsLust/RepoWorkshop.git/")]
    [InlineData("git@github.com:VenomsLust/RepoWorkshop.git")]
    [InlineData("ssh://git@github.com/VenomsLust/RepoWorkshop.git")]
    [InlineData("  https://GitHub.com/VenomsLust/RepoWorkshop.git  ")]
    public void ParsesGitHubUrls(string url) {
        GitHubRemote? remote = GitHubRemote.TryParse(url);

        Assert.NotNull(remote);
        Assert.Equal("github.com", remote.Host);
        Assert.Equal("VenomsLust/RepoWorkshop", remote.FullName);
        Assert.Equal("https://api.github.com/", remote.ApiBase);
        Assert.Equal("https://github.com/VenomsLust/RepoWorkshop", remote.WebUrl);
    }

    /// <summary>Other hosts parse (the resolver decides which hosts count), and use the Enterprise API path.</summary>
    [Fact]
    public void EnterpriseHostsUseTheApiV3Path() {
        GitHubRemote? remote = GitHubRemote.TryParse("git@ghe.example.com:team/tool.git");

        Assert.NotNull(remote);
        Assert.Equal("https://ghe.example.com/api/v3/", remote.ApiBase);
    }

    /// <summary>Local paths and URLs without exactly owner/name are rejected.</summary>
    [Theory]
    [InlineData(@"C:\repos\thing")]
    [InlineData("/srv/git/thing.git")]
    [InlineData("https://github.com/onlyowner")]
    [InlineData("https://dev.azure.com/org/project/_git/repo")]
    [InlineData("file:///C:/repos/thing")]
    public void RejectsOtherUrls(string url) {
        Assert.Null(GitHubRemote.TryParse(url));
    }
}
