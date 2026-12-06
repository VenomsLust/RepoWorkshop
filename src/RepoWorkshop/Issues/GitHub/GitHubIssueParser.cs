using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace RepoWorkshop.Issues.GitHub;

/// <summary>Turns GitHub REST API JSON into the shared issue types.</summary>
internal static class GitHubIssueParser {
    /// <summary>Whether an item from the issues endpoint is really a pull request (GitHub lists both).</summary>
    public static bool IsPullRequest(JsonNode issue) => issue["pull_request"] is not null;

    /// <summary>Parses an issue object.</summary>
    public static IssueSummary ParseIssue(JsonNode issue) {
        int number = issue["number"]!.GetValue<int>();
        string state = Str(issue, "state");
        string? reason = issue["state_reason"]?.GetValue<string>();
        bool closed = state == "closed";
        string status = closed && !string.IsNullOrEmpty(reason) ? $"closed ({reason.Replace('_', ' ')})" : state;
        return new IssueSummary(
            Id: number.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Key: $"#{number}",
            Title: Str(issue, "title"),
            State: closed ? IssueState.Closed : IssueState.Open,
            Status: status,
            Author: Login(issue["user"]),
            Labels: Names(issue["labels"], "name"),
            Assignees: Names(issue["assignees"], "login"),
            CommentCount: issue["comments"]?.GetValue<int>() ?? 0,
            CreatedAt: Date(issue, "created_at"),
            UpdatedAt: Date(issue, "updated_at"),
            Url: Str(issue, "html_url"));
    }

    /// <summary>The issue's description (empty when there is none).</summary>
    public static string ParseBody(JsonNode issue) => issue["body"]?.GetValue<string>() ?? "";

    /// <summary>Parses a comment object.</summary>
    public static IssueComment ParseComment(JsonNode comment) =>
        new(Login(comment["user"]), comment["body"]?.GetValue<string>() ?? "", Date(comment, "created_at"), Str(comment, "html_url"));

    /// <summary>A string property, or "" when missing.</summary>
    private static string Str(JsonNode node, string name) => node[name]?.GetValue<string>() ?? "";

    /// <summary>A user's login, or "ghost" (GitHub's name for deleted users).</summary>
    private static string Login(JsonNode? user) => user?["login"]?.GetValue<string>() ?? "ghost";

    /// <summary>A timestamp property, or the minimum value when missing.</summary>
    private static DateTimeOffset Date(JsonNode node, string name) =>
        node[name]?.GetValue<string>() is string s ? DateTimeOffset.Parse(s, System.Globalization.CultureInfo.InvariantCulture) : DateTimeOffset.MinValue;

    /// <summary>One property from each object in an array.</summary>
    private static IReadOnlyList<string> Names(JsonNode? array, string property) =>
        array is JsonArray a
            ? a.Select(n => n?[property]?.GetValue<string>()).OfType<string>().ToList()
            : [];
}
