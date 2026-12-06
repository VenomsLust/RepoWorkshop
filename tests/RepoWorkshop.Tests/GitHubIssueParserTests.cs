using System.Text.Json.Nodes;
using RepoWorkshop.Issues;
using RepoWorkshop.Issues.GitHub;

namespace RepoWorkshop.Tests;

/// <summary>Turning GitHub REST API JSON into the shared issue types.</summary>
public class GitHubIssueParserTests {
    /// <summary>An abbreviated issue as GitHub returns it.</summary>
    private const string ClosedIssue = """
        {
          "number": 42,
          "title": "Crash on startup",
          "state": "closed",
          "state_reason": "not_planned",
          "user": { "login": "octocat" },
          "labels": [ { "name": "bug" }, { "name": "ui" } ],
          "assignees": [ { "login": "hubot" } ],
          "comments": 3,
          "created_at": "2026-11-01T10:00:00Z",
          "updated_at": "2026-11-02T12:30:00Z",
          "html_url": "https://github.com/o/r/issues/42",
          "body": "Steps to reproduce"
        }
        """;

    /// <summary>All list fields, including the closed reason in the status text.</summary>
    [Fact]
    public void ParsesIssue() {
        JsonNode node = JsonNode.Parse(ClosedIssue)!;

        IssueSummary issue = GitHubIssueParser.ParseIssue(node);

        Assert.Equal("42", issue.Id);
        Assert.Equal("#42", issue.Key);
        Assert.Equal("Crash on startup", issue.Title);
        Assert.Equal(IssueState.Closed, issue.State);
        Assert.Equal("closed (not planned)", issue.Status);
        Assert.Equal("octocat", issue.Author);
        Assert.Equal(["bug", "ui"], issue.Labels);
        Assert.Equal(["hubot"], issue.Assignees);
        Assert.Equal(3, issue.CommentCount);
        Assert.Equal(new DateTimeOffset(2026, 11, 2, 12, 30, 0, TimeSpan.Zero), issue.UpdatedAt);
        Assert.Equal("https://github.com/o/r/issues/42", issue.Url);
        Assert.Equal("Steps to reproduce", GitHubIssueParser.ParseBody(node));
        Assert.False(GitHubIssueParser.IsPullRequest(node));
    }

    /// <summary>Missing optional fields (deleted user, null body, no labels) don't throw.</summary>
    [Fact]
    public void ToleratesMissingFields() {
        JsonNode node = JsonNode.Parse("""{ "number": 7, "title": "t", "state": "open", "state_reason": null, "user": null, "body": null }""")!;

        IssueSummary issue = GitHubIssueParser.ParseIssue(node);

        Assert.Equal(IssueState.Open, issue.State);
        Assert.Equal("open", issue.Status);
        Assert.Equal("ghost", issue.Author);
        Assert.Empty(issue.Labels);
        Assert.Equal("", GitHubIssueParser.ParseBody(node));
    }

    /// <summary>Pull requests in the issues list are recognized so they can be skipped.</summary>
    [Fact]
    public void RecognizesPullRequests() {
        JsonNode node = JsonNode.Parse("""{ "number": 8, "title": "PR", "state": "open", "pull_request": { "url": "x" } }""")!;

        Assert.True(GitHubIssueParser.IsPullRequest(node));
    }

    /// <summary>Comments keep author, body, time and link.</summary>
    [Fact]
    public void ParsesComment() {
        JsonNode node = JsonNode.Parse("""
            { "user": { "login": "hubot" }, "body": "Same here", "created_at": "2026-11-03T08:00:00Z", "html_url": "https://github.com/o/r/issues/42#c1" }
            """)!;

        IssueComment comment = GitHubIssueParser.ParseComment(node);

        Assert.Equal("hubot", comment.Author);
        Assert.Equal("Same here", comment.Body);
        Assert.Equal("https://github.com/o/r/issues/42#c1", comment.Url);
    }
}
