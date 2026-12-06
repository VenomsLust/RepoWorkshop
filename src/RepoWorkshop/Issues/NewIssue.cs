using System.Collections.Generic;

namespace RepoWorkshop.Issues;

/// <summary>An issue to create.</summary>
/// <param name="Title">The title (required).</param>
/// <param name="Body">The description; may be empty.</param>
/// <param name="Labels">Labels to apply; trackers that don't support some may reject them.</param>
public sealed record NewIssue(string Title, string Body, IReadOnlyList<string> Labels);
