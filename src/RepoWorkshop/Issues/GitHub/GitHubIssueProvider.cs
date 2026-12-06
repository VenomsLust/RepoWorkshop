using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace RepoWorkshop.Issues.GitHub;

/// <summary>
/// GitHub Issues for one repository, over the REST API. Requests are authenticated with the
/// first signed-in account that can see the repository; public repositories also work signed out.
/// </summary>
public sealed class GitHubIssueProvider : IIssueProvider {
    /// <summary>Most issues requested per page (GitHub's maximum).</summary>
    private const int PageSize = 100;

    /// <summary>Most pages read for one list.</summary>
    private const int MaxPages = 5;

    /// <summary>Shared HTTP client (connections are pooled).</summary>
    private static readonly HttpClient Http = CreateClient();

    /// <summary>The repository.</summary>
    private readonly GitHubRemote _remote;

    /// <summary>Supplies tokens from Git Credential Manager.</summary>
    private readonly GitHubCredentials _credentials;

    /// <summary>Serializes working out which account to use.</summary>
    private readonly SemaphoreSlim _authLock = new(1, 1);

    /// <summary>Whether <see cref="_token"/> has been worked out.</summary>
    private bool _authResolved;

    /// <summary>The token in use, or null to call the API anonymously.</summary>
    private string? _token;

    /// <summary>The account <see cref="_token"/> belongs to.</summary>
    private string? _account;

    /// <summary>Creates the provider for <paramref name="remote"/>.</summary>
    public GitHubIssueProvider(GitHubRemote remote, GitHubCredentials credentials) {
        _remote = remote;
        _credentials = credentials;
    }

    /// <inheritdoc />
    public string TrackerName => "GitHub";

    /// <inheritdoc />
    public string ProjectName => _remote.FullName;

    /// <inheritdoc />
    public string WebUrl => _remote.WebUrl + "/issues";

    /// <inheritdoc />
    public string? SignedInAs => _account;

    /// <inheritdoc />
    public string ToDisplayMarkdown(string text) => GitHubMarkdown.ToDisplayMarkdown(text, _remote);

    /// <inheritdoc />
    public async Task<IReadOnlyList<IssueSummary>> ListAsync(IssueQuery query, CancellationToken ct = default) {
        int max = Math.Max(1, query.Max);
        List<IssueSummary> issues = [];
        string state = query.State switch {
            IssueStateFilter.Closed => "closed",
            IssueStateFilter.All => "all",
            _ => "open",
        };

        for (int page = 1; page <= MaxPages && issues.Count < max; page++) {
            JsonArray items;
            if (string.IsNullOrWhiteSpace(query.Search)) {
                items = (JsonArray)(await SendAsync(HttpMethod.Get,
                    $"repos/{_remote.FullName}/issues?state={state}&sort=updated&direction=desc&per_page={PageSize}&page={page}", null, ct))!;
            } else {
                string qualifiers = $"repo:{_remote.FullName} is:issue" + (state == "all" ? "" : $" is:{state}");
                string q = Uri.EscapeDataString($"{qualifiers} {query.Search.Trim()}");
                JsonNode result = (await SendAsync(HttpMethod.Get, $"search/issues?q={q}&sort=updated&order=desc&per_page={PageSize}&page={page}", null, ct))!;
                items = result["items"] as JsonArray ?? [];
            }

            issues.AddRange(items.OfType<JsonNode>().Where(i => !GitHubIssueParser.IsPullRequest(i)).Select(GitHubIssueParser.ParseIssue));
            if (items.Count < PageSize) {
                break;
            }
        }
        return issues.Take(max).ToList();
    }

    /// <inheritdoc />
    public async Task<IssueDetail> GetAsync(string id, CancellationToken ct = default) {
        string number = Number(id);
        JsonNode issue = (await SendAsync(HttpMethod.Get, $"repos/{_remote.FullName}/issues/{number}", null, ct))!;
        if (GitHubIssueParser.IsPullRequest(issue)) {
            throw new IssueTrackerException(IssueTrackerErrorKind.NotFound, $"#{number} in {_remote.FullName} is a pull request, not an issue.");
        }
        JsonArray comments = (JsonArray)(await SendAsync(HttpMethod.Get,
            $"repos/{_remote.FullName}/issues/{number}/comments?per_page={PageSize}", null, ct))!;
        return new IssueDetail(GitHubIssueParser.ParseIssue(issue), GitHubIssueParser.ParseBody(issue),
            comments.OfType<JsonNode>().Select(GitHubIssueParser.ParseComment).ToList());
    }

    /// <inheritdoc />
    public async Task<IssueSummary> CreateAsync(NewIssue issue, CancellationToken ct = default) {
        JsonObject body = new() {
            ["title"] = issue.Title,
            ["body"] = issue.Body,
        };
        if (issue.Labels.Count > 0) {
            body["labels"] = new JsonArray(issue.Labels.Select(l => (JsonNode?)JsonValue.Create(l)).ToArray());
        }
        JsonNode created = (await SendAsync(HttpMethod.Post, $"repos/{_remote.FullName}/issues", body, ct, write: true))!;
        return GitHubIssueParser.ParseIssue(created);
    }

    /// <inheritdoc />
    public async Task<IssueComment> AddCommentAsync(string id, string body, CancellationToken ct = default) {
        JsonNode created = (await SendAsync(HttpMethod.Post, $"repos/{_remote.FullName}/issues/{Number(id)}/comments",
            new JsonObject { ["body"] = body }, ct, write: true))!;
        return GitHubIssueParser.ParseComment(created);
    }

    /// <inheritdoc />
    public async Task<IssueSummary> SetStateAsync(string id, IssueState state, CancellationToken ct = default) {
        JsonObject body = state == IssueState.Closed
            ? new JsonObject { ["state"] = "closed", ["state_reason"] = "completed" }
            : new JsonObject { ["state"] = "open" };
        JsonNode updated = (await SendAsync(HttpMethod.Patch, $"repos/{_remote.FullName}/issues/{Number(id)}", body, ct, write: true))!;
        return GitHubIssueParser.ParseIssue(updated);
    }

    /// <summary>The issue number from "12" or "#12".</summary>
    private static string Number(string id) {
        string number = id.Trim().TrimStart('#');
        return number.Length > 0 && number.All(char.IsAsciiDigit)
            ? number
            : throw new IssueTrackerException(IssueTrackerErrorKind.Invalid, $"\"{id}\" is not a GitHub issue number.");
    }

    /// <summary>Creates the HTTP client with the headers GitHub asks for.</summary>
    private static HttpClient CreateClient() {
        HttpClient client = new() { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RepoWorkshop", "1.0"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return client;
    }

    /// <summary>Sends a request and returns the parsed JSON response (null for an empty body).</summary>
    private async Task<JsonNode?> SendAsync(HttpMethod method, string path, JsonNode? body, CancellationToken ct, bool write = false) {
        await EnsureAuthAsync(ct);
        if (write && _token is null) {
            throw new IssueTrackerException(IssueTrackerErrorKind.AuthRequired,
                $"Sign in to GitHub (Settings > GitHub) with an account that can write to {_remote.FullName}.");
        }

        using HttpResponseMessage response = await SendRawAsync(method, path, body, _token, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized && _token is not null) {
            // The stored token was revoked or expired; work out the account again next time.
            _authResolved = false;
        }
        string text = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) {
            throw Error(response, text);
        }
        return text.Length == 0 ? null : JsonNode.Parse(text);
    }

    /// <summary>Sends one request with an optional token.</summary>
    private async Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string path, JsonNode? body, string? token, CancellationToken ct) {
        using HttpRequestMessage request = new(method, _remote.ApiBase + path);
        if (token is not null) {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        if (body is not null) {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        }
        try {
            return await Http.SendAsync(request, ct);
        } catch (HttpRequestException ex) {
            throw new IssueTrackerException(IssueTrackerErrorKind.Other, $"Couldn't reach {_remote.Host}: {ex.Message}", ex);
        } catch (TaskCanceledException ex) when (!ct.IsCancellationRequested) {
            throw new IssueTrackerException(IssueTrackerErrorKind.Other, $"{_remote.Host} didn't answer in time.", ex);
        }
    }

    /// <summary>Picks the first signed-in account that can see the repository, or anonymous access for a public one.</summary>
    private async Task EnsureAuthAsync(CancellationToken ct) {
        if (_authResolved) {
            return;
        }
        await _authLock.WaitAsync(ct);
        try {
            if (_authResolved) {
                return;
            }
            IReadOnlyList<(string Account, string Token)> tokens = await _credentials.GetTokensAsync(_remote.Host, ct);
            foreach ((string account, string token) in tokens) {
                if (await CheckAccessAsync(token, ct)) {
                    (_token, _account, _authResolved) = (token, account, true);
                    return;
                }
            }
            if (await CheckAccessAsync(null, ct)) {
                (_token, _account, _authResolved) = (null, null, true);
                return;
            }
            string message = tokens.Count == 0
                ? $"Sign in to GitHub (Settings > GitHub) to see the issues of {_remote.FullName}."
                : $"None of your GitHub accounts ({string.Join(", ", tokens.Select(t => t.Account))}) can see {_remote.FullName}. Sign in with one that can (Settings > GitHub).";
            throw new IssueTrackerException(IssueTrackerErrorKind.AuthRequired, message);
        } finally {
            _authLock.Release();
        }
    }

    /// <summary>Whether the repository is visible with this token (or anonymously); throws if its issues are turned off.</summary>
    private async Task<bool> CheckAccessAsync(string? token, CancellationToken ct) {
        using HttpResponseMessage response = await SendRawAsync(HttpMethod.Get, $"repos/{_remote.FullName}", null, token, ct);
        if (!response.IsSuccessStatusCode) {
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests && IsRateLimited(response)) {
                throw Error(response, await response.Content.ReadAsStringAsync(ct));
            }
            return false;
        }
        JsonNode? repo = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct));
        if (repo?["has_issues"]?.GetValue<bool>() == false) {
            throw new IssueTrackerException(IssueTrackerErrorKind.NotFound, $"Issues are turned off for {_remote.FullName}.");
        }
        return true;
    }

    /// <summary>Whether GitHub refused the request because the rate limit is used up.</summary>
    private static bool IsRateLimited(HttpResponseMessage response) =>
        response.Headers.TryGetValues("x-ratelimit-remaining", out IEnumerable<string>? values) && values.FirstOrDefault() == "0";

    /// <summary>Turns an error response into an exception with GitHub's message.</summary>
    private IssueTrackerException Error(HttpResponseMessage response, string text) {
        string detail = "";
        try {
            detail = JsonNode.Parse(text)?["message"]?.GetValue<string>() ?? "";
        } catch (System.Text.Json.JsonException) {
            // Not JSON; use the status code alone.
        }
        string suffix = detail.Length > 0 ? $": {detail}" : "";
        return response.StatusCode switch {
            HttpStatusCode.Unauthorized => new(IssueTrackerErrorKind.AuthRequired,
                $"GitHub rejected the sign-in{suffix}. Sign in again under Settings > GitHub."),
            HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests when IsRateLimited(response) => new(IssueTrackerErrorKind.RateLimited,
                "GitHub's rate limit is used up; try again in a few minutes" + (_token is null ? ", or sign in (Settings > GitHub) for a higher limit." : ".")),
            HttpStatusCode.Forbidden => new(IssueTrackerErrorKind.AuthRequired,
                $"{(_account ?? "This account")} isn't allowed to do that in {_remote.FullName}{suffix}."),
            HttpStatusCode.NotFound => new(IssueTrackerErrorKind.NotFound, $"Not found in {_remote.FullName}{suffix}."),
            HttpStatusCode.Gone => new(IssueTrackerErrorKind.NotFound, $"Issues are turned off for {_remote.FullName}."),
            HttpStatusCode.UnprocessableEntity => new(IssueTrackerErrorKind.Invalid, $"GitHub rejected the request{suffix}."),
            _ => new(IssueTrackerErrorKind.Other, $"GitHub returned {(int)response.StatusCode}{suffix}."),
        };
    }
}
