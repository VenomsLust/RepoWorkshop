using System;

namespace RepoWorkshop.Issues;

/// <summary>A comment on an issue.</summary>
/// <param name="Author">Who wrote it.</param>
/// <param name="Body">The text (Markdown on GitHub).</param>
/// <param name="CreatedAt">When it was posted.</param>
/// <param name="Url">The comment's web page.</param>
public sealed record IssueComment(string Author, string Body, DateTimeOffset CreatedAt, string Url) {
    /// <summary>The author and time, for display above the comment.</summary>
    public string Header => $"{Author} · {CreatedAt.ToLocalTime():yyyy-MM-dd HH:mm}";
}
