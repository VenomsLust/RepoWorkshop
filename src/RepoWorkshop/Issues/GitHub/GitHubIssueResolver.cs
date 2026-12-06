using System;
using System.Collections.Generic;
using System.Linq;
using RepoWorkshop.Models;

namespace RepoWorkshop.Issues.GitHub;

/// <summary>Recognizes repositories whose remotes point at GitHub (github.com, plus any GitHub Enterprise hosts given).</summary>
public sealed class GitHubIssueResolver : IIssueTrackerResolver {
    /// <summary>Supplies tokens to the providers.</summary>
    private readonly GitHubCredentials _credentials;

    /// <summary>The GitHub servers recognized.</summary>
    private readonly HashSet<string> _hosts;

    /// <summary>Creates the resolver for github.com and <paramref name="enterpriseHosts"/>.</summary>
    public GitHubIssueResolver(GitHubCredentials credentials, IEnumerable<string>? enterpriseHosts = null) {
        _credentials = credentials;
        _hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { GitHubRemote.GitHubCom };
        _hosts.UnionWith(enterpriseHosts ?? []);
    }

    /// <inheritdoc />
    public IIssueProvider? TryCreate(RepoModel repo, IReadOnlyList<GitRemote> remotes) {
        GitHubRemote? remote = remotes
            .Select(r => GitHubRemote.TryParse(r.Url))
            .FirstOrDefault(r => r is not null && _hosts.Contains(r.Host));
        return remote is null ? null : new GitHubIssueProvider(remote, _credentials);
    }
}
