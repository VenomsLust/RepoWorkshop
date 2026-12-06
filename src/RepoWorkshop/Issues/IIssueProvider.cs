using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace RepoWorkshop.Issues;

/// <summary>
/// One repository's issue tracker. GitHub Issues is the first implementation; others (Jira,
/// GitLab, Azure Boards…) implement the same members, mapping their workflows onto
/// <see cref="IssueState"/> and keeping their own wording in <see cref="IssueSummary.Status"/>.
/// Failures throw <see cref="IssueTrackerException"/>.
/// </summary>
public interface IIssueProvider {
    /// <summary>The tracker's name, e.g. "GitHub".</summary>
    string TrackerName { get; }

    /// <summary>Which project or repository on the tracker, e.g. "owner/repo" or a Jira project key.</summary>
    string ProjectName { get; }

    /// <summary>The issue list's web page.</summary>
    string WebUrl { get; }

    /// <summary>The account requests are made as; null when signed out or not yet known (before the first request).</summary>
    string? SignedInAs { get; }

    /// <summary>
    /// Converts an issue's or comment's text into Markdown for display: GitHub links its #123 and
    /// @user references; a tracker with another markup (such as Jira's) would convert it here.
    /// </summary>
    string ToDisplayMarkdown(string text);

    /// <summary>Lists issues, most recently updated first.</summary>
    Task<IReadOnlyList<IssueSummary>> ListAsync(IssueQuery query, CancellationToken ct = default);

    /// <summary>Gets one issue with its description and comments.</summary>
    Task<IssueDetail> GetAsync(string id, CancellationToken ct = default);

    /// <summary>Creates an issue.</summary>
    Task<IssueSummary> CreateAsync(NewIssue issue, CancellationToken ct = default);

    /// <summary>Adds a comment.</summary>
    Task<IssueComment> AddCommentAsync(string id, string body, CancellationToken ct = default);

    /// <summary>Closes or reopens an issue.</summary>
    Task<IssueSummary> SetStateAsync(string id, IssueState state, CancellationToken ct = default);
}
