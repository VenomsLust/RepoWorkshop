using System.Collections.Generic;
using RepoWorkshop.Models;

namespace RepoWorkshop.Issues;

/// <summary>
/// Recognizes repositories that use one kind of tracker. The GitHub resolver looks at the remotes;
/// a tracker that can't be inferred from remotes (such as Jira) would read per-repository
/// settings from <see cref="RepoModel"/> instead.
/// </summary>
public interface IIssueTrackerResolver {
    /// <summary>Returns a provider for this repository, or null if it doesn't use this tracker.</summary>
    /// <param name="repo">The saved repository.</param>
    /// <param name="remotes">The repository's remotes, "origin" first.</param>
    IIssueProvider? TryCreate(RepoModel repo, IReadOnlyList<GitRemote> remotes);
}
