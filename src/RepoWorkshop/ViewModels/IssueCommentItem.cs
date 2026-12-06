namespace RepoWorkshop.ViewModels;

/// <summary>A comment as the Issues tab shows it.</summary>
/// <param name="Header">The author and time.</param>
/// <param name="Markdown">The text, prepared for display by the tracker (e.g. with #123 linked).</param>
public sealed record IssueCommentItem(string Header, string Markdown);
