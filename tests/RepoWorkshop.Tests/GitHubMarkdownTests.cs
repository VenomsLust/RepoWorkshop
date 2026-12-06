using RepoWorkshop.Issues.GitHub;

namespace RepoWorkshop.Tests;

/// <summary>Preparing GitHub issue text for display: reference links and hard line breaks.</summary>
public class GitHubMarkdownTests {
    /// <summary>The repository the references point into.</summary>
    private static readonly GitHubRemote Remote = new("github.com", "o", "r");

    /// <summary>Plain references become links to the issue and the profile.</summary>
    [Fact]
    public void LinksIssueAndUserReferences() {
        Assert.Equal(
            "Fixed in [#12](https://github.com/o/r/issues/12) by [@octo-cat](https://github.com/octo-cat).",
            GitHubMarkdown.ToDisplayMarkdown("Fixed in #12 by @octo-cat.", Remote));
    }

    /// <summary>Inline code, fenced code, existing links, autolinks and URLs are not touched.</summary>
    [Theory]
    [InlineData("Use `#12` and `@user` literally")]
    [InlineData("See [issue #12](https://example.com/#12) and ![@img](https://x/@a.png)")]
    [InlineData("<https://example.com/#12> and https://example.com/a/@b/#3")]
    [InlineData("```\n#12 @user\n```")]
    [InlineData("~~~~\n```\n#12\n~~~~")]
    public void LeavesCodeLinksAndUrlsAlone(string markdown) {
        Assert.Equal(markdown, GitHubMarkdown.ToDisplayMarkdown(markdown, Remote));
    }

    /// <summary>Things that only look like references: headings, emails, HTML entities, decorators in prose.</summary>
    [Theory]
    [InlineData("# Heading")]
    [InlineData("mail me@example.com")]
    [InlineData("&#39; entity")]
    [InlineData("C#12 is not an issue")]
    [InlineData("trailing-@")]
    public void IgnoresLookAlikes(string markdown) {
        Assert.Equal(markdown, GitHubMarkdown.ToDisplayMarkdown(markdown, Remote));
    }

    /// <summary>Single newlines become hard breaks, as on GitHub; blank lines, fenced code and CRLF are handled.</summary>
    [Fact]
    public void KeepsLineBreaks() {
        Assert.Equal(
            "**Goal**  \nRender it.\n\n- a  \n- b\n```\ncode\nmore\n```",
            GitHubMarkdown.ToDisplayMarkdown("**Goal**\r\nRender it.\r\n\r\n- a\r\n- b\r\n```\r\ncode\r\nmore\r\n```", Remote));
    }

    /// <summary>Text after a closed fence is linked again.</summary>
    [Fact]
    public void ResumesAfterFence() {
        Assert.Equal(
            "```\n#1\n```\nsee [#2](https://github.com/o/r/issues/2)",
            GitHubMarkdown.ToDisplayMarkdown("```\n#1\n```\nsee #2", Remote));
    }
}
