using System.Collections.Generic;

namespace RepoWorkshop.Issues;

/// <summary>An issue with its description and comments.</summary>
/// <param name="Issue">The issue's list fields.</param>
/// <param name="Body">The description (Markdown on GitHub); empty when there is none.</param>
/// <param name="Comments">Comments, oldest first.</param>
public sealed record IssueDetail(IssueSummary Issue, string Body, IReadOnlyList<IssueComment> Comments);
