using System;
using System.Collections.Generic;

namespace RepoWorkshop.Issues;

/// <summary>An issue as shown in a list, in a form shared by every tracker.</summary>
/// <param name="Id">The tracker's identifier, as passed back to the provider (GitHub: "12"; Jira: "PROJ-12").</param>
/// <param name="Key">The identifier as people write it (GitHub: "#12"; Jira: "PROJ-12").</param>
/// <param name="Title">The title or summary.</param>
/// <param name="State">Open or closed.</param>
/// <param name="Status">The tracker's own status text (e.g. "open", "closed (not planned)", "In Review").</param>
/// <param name="Author">Who opened it.</param>
/// <param name="Labels">Labels, tags or components.</param>
/// <param name="Assignees">Who it is assigned to.</param>
/// <param name="CommentCount">Number of comments.</param>
/// <param name="CreatedAt">When it was opened.</param>
/// <param name="UpdatedAt">When it last changed.</param>
/// <param name="Url">The issue's web page.</param>
public sealed record IssueSummary(
    string Id,
    string Key,
    string Title,
    IssueState State,
    string Status,
    string Author,
    IReadOnlyList<string> Labels,
    IReadOnlyList<string> Assignees,
    int CommentCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string Url) {
    /// <summary>Whether the issue is open.</summary>
    public bool IsOpen => State == IssueState.Open;

    /// <summary>Whether the issue has any labels.</summary>
    public bool HasLabels => Labels.Count > 0;

    /// <summary>The labels as one comma-separated line.</summary>
    public string LabelsText => string.Join(", ", Labels);

    /// <summary>The last update in local time, for lists.</summary>
    public string UpdatedText => UpdatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
}
