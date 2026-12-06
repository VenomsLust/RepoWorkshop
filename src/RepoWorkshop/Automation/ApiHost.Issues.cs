using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RepoWorkshop.Api;
using RepoWorkshop.Issues;
using RepoWorkshop.ViewModels;

namespace RepoWorkshop.Automation;

/// <summary>The API's issue tracker methods. Changes on the tracker are public, so each one asks the user first.</summary>
public sealed partial class ApiHost {
    /// <summary>Default number of issues returned by issue.list.</summary>
    private const int DefaultIssueCount = 30;

    /// <summary>Maximum number of issues returned by issue.list.</summary>
    private const int MaxIssueCount = 100;

    /// <summary>How much of a long text the confirmation dialog shows.</summary>
    private const int ConfirmPreviewChars = 600;

    /// <summary>The required "issue" parameter.</summary>
    private static readonly ApiParamInfo IssueParam = P("issue", "string", "Issue number or key, e.g. 12, #12 or PROJ-12.", required: true);

    /// <summary>Defines the issue methods.</summary>
    private static IEnumerable<ApiMethodInfo> BuildIssueMethods() {
        yield return Query("issue.list", "List the repository's issues (GitHub Issues for GitHub remotes), most recently updated first.",
            [RepoParam, ProjectScopeParam,
             P("state", "string", "open (default), closed or all."),
             P("search", "string", "Only issues matching this text."),
             P("max", "int", $"Maximum issues to return (default {DefaultIssueCount}, at most {MaxIssueCount}).")],
            async call => {
                RepoViewModel repo = call.Repo();
                IIssueProvider provider = await IssueProviderAsync(call, repo);
                IssueStateFilter state = (call.String("state") ?? "open").ToLowerInvariant() switch {
                    "open" => IssueStateFilter.Open,
                    "closed" => IssueStateFilter.Closed,
                    "all" => IssueStateFilter.All,
                    _ => throw ApiCall.Invalid("\"state\" must be open, closed or all."),
                };
                int max = Math.Clamp(call.Int("max", DefaultIssueCount), 1, MaxIssueCount);
                IReadOnlyList<IssueSummary> issues = await provider.ListAsync(new IssueQuery(state, call.String("search"), max));
                return new {
                    Repo = repo.Name,
                    Tracker = provider.TrackerName,
                    Project = provider.ProjectName,
                    provider.SignedInAs,
                    Issues = issues.Select(IssueDto),
                };
            });

        yield return Query("issue.show", "An issue's details, description and comments.",
            [RepoParam, ProjectScopeParam, IssueParam],
            async call => {
                RepoViewModel repo = call.Repo();
                IIssueProvider provider = await IssueProviderAsync(call, repo);
                IssueDetail detail = await provider.GetAsync(call.RequiredString("issue"));
                return new {
                    Repo = repo.Name,
                    Issue = IssueDto(detail.Issue),
                    detail.Body,
                    Comments = detail.Comments.Select(c => new { c.Author, c.Body, c.CreatedAt, c.Url }),
                };
            });

        yield return Command("issue.create", "Create an issue. Asks the user to confirm.",
            [RepoParam, ProjectScopeParam,
             P("title", "string", "Title.", required: true),
             P("message", "string", "Description (Markdown on GitHub); --message-file reads it from a file."),
             P("labels", "string[]", "Labels to apply.")],
            async call => {
                RepoViewModel repo = call.Repo();
                IIssueProvider provider = await IssueProviderAsync(call, repo);
                string title = call.RequiredString("title").Trim();
                string body = call.String("message") ?? "";
                IReadOnlyList<string> labels = call.StringList("labels");
                string labelLine = labels.Count > 0 ? $"\nLabels: {string.Join(", ", labels)}" : "";
                await call.ConfirmAsync("Create issue",
                    $"Create a {provider.TrackerName} issue in {provider.ProjectName}:\n\n{title}{labelLine}\n\n{Preview(body)}", "Create issue");
                IssueSummary created = await provider.CreateAsync(new NewIssue(title, body, labels));
                call.Services.Log.Info($"[{repo.Name}] Created issue {created.Key} via API: {created.Title}");
                _ = repo.Issues.ReloadIfLoadedAsync(created);
                return new { Repo = repo.Name, Issue = IssueDto(created) };
            });

        yield return Command("issue.comment", "Add a comment to an issue. Asks the user to confirm.",
            [RepoParam, ProjectScopeParam, IssueParam,
             P("message", "string", "Comment text (Markdown on GitHub); --message-file reads it from a file.", required: true)],
            async call => {
                RepoViewModel repo = call.Repo();
                IIssueProvider provider = await IssueProviderAsync(call, repo);
                IssueSummary issue = (await provider.GetAsync(call.RequiredString("issue"))).Issue;
                string body = call.RequiredString("message");
                await call.ConfirmAsync("Comment on issue",
                    $"Comment on {provider.TrackerName} issue {issue.Key} in {provider.ProjectName} ({issue.Title}):\n\n{Preview(body)}", "Comment");
                IssueComment comment = await provider.AddCommentAsync(issue.Id, body);
                call.Services.Log.Info($"[{repo.Name}] Commented on issue {issue.Key} via API.");
                _ = repo.Issues.ReloadIfLoadedAsync();
                return new { Repo = repo.Name, Issue = issue.Key, comment.Url };
            });

        foreach (IssueState target in new[] { IssueState.Closed, IssueState.Open }) {
            string verb = target == IssueState.Closed ? "Close" : "Reopen";
            string done = target == IssueState.Closed ? "Closed" : "Reopened";
            yield return Command($"issue.{verb.ToLowerInvariant()}", $"{verb} an issue. Asks the user to confirm.",
                [RepoParam, ProjectScopeParam, IssueParam],
                async call => {
                    RepoViewModel repo = call.Repo();
                    IIssueProvider provider = await IssueProviderAsync(call, repo);
                    IssueSummary issue = (await provider.GetAsync(call.RequiredString("issue"))).Issue;
                    if (issue.State == target) {
                        return new { Repo = repo.Name, Issue = IssueDto(issue), Changed = false };
                    }
                    await call.ConfirmAsync($"{verb} issue",
                        $"{verb} {provider.TrackerName} issue {issue.Key} in {provider.ProjectName}:\n\n{issue.Title}", verb);
                    IssueSummary updated = await provider.SetStateAsync(issue.Id, target);
                    call.Services.Log.Info($"[{repo.Name}] {done} issue {issue.Key} via API.");
                    _ = repo.Issues.ReloadIfLoadedAsync(updated);
                    return new { Repo = repo.Name, Issue = IssueDto(updated), Changed = true };
                });
        }

        yield return Command("issue.branch", "Create a local branch for an issue from HEAD and switch to it (named like 12-short-title unless \"name\" is given).",
            [RepoParam, ProjectScopeParam, IssueParam, P("name", "string", "Branch name to use instead of the suggested one.")],
            async call => {
                RepoViewModel repo = call.Repo();
                IIssueProvider provider = await IssueProviderAsync(call, repo);
                IssueSummary issue = (await provider.GetAsync(call.RequiredString("issue"))).Issue;
                string name = call.String("name")?.Trim() is { Length: > 0 } given ? given : IssueBranchName.For(issue);
                if (!await call.Services.Git.IsValidBranchNameAsync(repo.Path, name)) {
                    throw ApiCall.Invalid($"\"{name}\" is not a valid branch name.");
                }
                await RunAsync(call, "Create branch", r => r.CreateBranchAsync(name, null, checkout: true));
                return new { Repo = repo.Name, Issue = issue.Key, Branch = name, Status = RepoSummary(repo) };
            });
    }

    /// <summary>The repository's tracker; throws not-found when it has none.</summary>
    private static async Task<IIssueProvider> IssueProviderAsync(ApiCall call, RepoViewModel repo) =>
        await call.Services.Issues.GetProviderAsync(repo.Model)
        ?? throw ApiCall.NotFound($"{repo.Name}'s remotes don't point at a supported issue tracker (GitHub).");

    /// <summary>An issue's fields for API results.</summary>
    private static object IssueDto(IssueSummary i) => new {
        i.Key,
        i.Id,
        i.Title,
        State = i.State.ToString().ToLowerInvariant(),
        i.Status,
        i.Author,
        i.Labels,
        i.Assignees,
        Comments = i.CommentCount,
        i.CreatedAt,
        i.UpdatedAt,
        i.Url,
    };

    /// <summary>The start of a long text, for confirmation dialogs.</summary>
    private static string Preview(string text) =>
        text.Length <= ConfirmPreviewChars ? text : text[..ConfirmPreviewChars] + "…";
}
