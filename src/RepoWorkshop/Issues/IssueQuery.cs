namespace RepoWorkshop.Issues;

/// <summary>What to list.</summary>
/// <param name="State">Open, closed or all issues.</param>
/// <param name="Search">Free text to match; null or empty for no filter.</param>
/// <param name="Max">The most issues to return, most recently updated first.</param>
public sealed record IssueQuery(IssueStateFilter State, string? Search, int Max);
