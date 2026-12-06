using RepoWorkshop.Issues;

namespace RepoWorkshop.Tests;

/// <summary>Suggested branch names for issues.</summary>
public class IssueBranchNameTests {
    /// <summary>The key (without "#") and a lower-case, dash-separated title.</summary>
    [Theory]
    [InlineData("#12", "Fix: login crashes on Windows 11!", "12-fix-login-crashes-on-windows-11")]
    [InlineData("PROJ-7", "Add  OAuth / SSO support", "PROJ-7-add-oauth-sso-support")]
    [InlineData("#3", "!!!", "3")]
    public void SuggestsNames(string key, string title, string expected) {
        Assert.Equal(expected, IssueBranchName.For(Issue(key, title)));
    }

    /// <summary>Long titles are cut without leaving a trailing dash.</summary>
    [Fact]
    public void LimitsTitleLength() {
        string slug = IssueBranchName.Slug("This is a very long issue title that goes on and on and on forever");

        Assert.True(slug.Length <= 40);
        Assert.False(slug.EndsWith('-'));
    }

    /// <summary>An issue with only the fields the names use.</summary>
    private static IssueSummary Issue(string key, string title) =>
        new(key.TrimStart('#'), key, title, IssueState.Open, "open", "me", [], [], 0, DateTimeOffset.Now, DateTimeOffset.Now, "");
}
