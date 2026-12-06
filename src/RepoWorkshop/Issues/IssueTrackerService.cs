using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RepoWorkshop.Models;
using RepoWorkshop.Services;

namespace RepoWorkshop.Issues;

/// <summary>Finds each repository's issue tracker by asking the registered resolvers in order.</summary>
public sealed class IssueTrackerService {
    /// <summary>Reads the repositories' remotes.</summary>
    private readonly GitService _git;

    /// <summary>The trackers that can be recognized, most preferred first.</summary>
    private readonly IReadOnlyList<IIssueTrackerResolver> _resolvers;

    /// <summary>Providers already made, by repository path and remote URLs (so a changed remote is noticed).</summary>
    private readonly ConcurrentDictionary<string, IIssueProvider?> _providers = new();

    /// <summary>Creates the service with the given resolvers, most preferred first.</summary>
    public IssueTrackerService(GitService git, IReadOnlyList<IIssueTrackerResolver> resolvers) {
        _git = git;
        _resolvers = resolvers;
    }

    /// <summary>The repository's issue tracker, or null if none of the resolvers recognizes it.</summary>
    public async Task<IIssueProvider?> GetProviderAsync(RepoModel repo) {
        IReadOnlyList<GitRemote> remotes = await _git.GetRemoteUrlsAsync(repo.Path);
        string key = repo.Path + "|" + string.Join("|", remotes.Select(r => r.Url));
        return _providers.GetOrAdd(key, _ => _resolvers.Select(r => r.TryCreate(repo, remotes)).FirstOrDefault(p => p is not null));
    }
}
