using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RepoWorkshop.Issues;

namespace RepoWorkshop.ViewModels;

/// <summary>The repository's Issues tab: its tracker's issues, one issue's details, and the actions on them.</summary>
public partial class IssuesViewModel : ViewModelBase {
    /// <summary>The most issues listed at once.</summary>
    private const int ListSize = 100;

    /// <summary>The repository these issues belong to.</summary>
    private readonly RepoViewModel _repo;

    /// <summary>Shared app services.</summary>
    private readonly AppServices _services;

    /// <summary>The repository's tracker, as of the last refresh; null when it has none.</summary>
    private IIssueProvider? _provider;

    /// <summary>Incremented per detail load, so a slow earlier load doesn't overwrite a later one.</summary>
    private int _detailVersion;

    /// <summary>Creates the tab for <paramref name="repo"/>; issues load the first time it is shown.</summary>
    public IssuesViewModel(RepoViewModel repo, AppServices services) {
        _repo = repo;
        _services = services;
        Items.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasIssues));
    }

    /// <summary>The listed issues, most recently updated first.</summary>
    public ObservableCollection<IssueSummary> Items { get; } = [];

    /// <summary>The state filter choices.</summary>
    public IssueStateFilter[] StateFilters { get; } = Enum.GetValues<IssueStateFilter>();

    /// <summary>Whether any issues are listed.</summary>
    public bool HasIssues => Items.Count > 0;

    /// <summary>Whether the list has been loaded at least once.</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>The issue whose details are shown.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateBranchCommand))]
    public partial IssueSummary? SelectedIssue { get; set; }

    /// <summary>Which issues to list.</summary>
    [ObservableProperty]
    public partial IssueStateFilter StateFilter { get; set; } = IssueStateFilter.Open;

    /// <summary>Text to search for; applied on Refresh (or Enter).</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    /// <summary>The selected issue's description and comments.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDetail), nameof(ShowPlaceholder), nameof(ToggleStateText))]
    [NotifyCanExecuteChangedFor(nameof(AddCommentCommand), nameof(ToggleStateCommand))]
    public partial IssueDetail? Detail { get; set; }

    /// <summary>The shown issue's description as display Markdown ("No description." when empty).</summary>
    [ObservableProperty]
    public partial string DetailBody { get; set; } = "";

    /// <summary>The shown issue's comments, prepared for display.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<IssueCommentItem> DetailComments { get; set; } = [];

    /// <summary>Whether a request to the tracker is running.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateIssueCommand), nameof(AddCommentCommand), nameof(ToggleStateCommand))]
    public partial bool IsLoading { get; set; }

    /// <summary>Which tracker this is and how many issues are listed, or why nothing is.</summary>
    [ObservableProperty]
    public partial string StatusText { get; set; } = "";

    /// <summary>Whether the repository has a recognized tracker.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartNewIssueCommand), nameof(OpenInBrowserCommand))]
    public partial bool HasTracker { get; set; }

    /// <summary>The comment being written.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommentCommand))]
    public partial string NewCommentText { get; set; } = "";

    /// <summary>Whether the new-issue form is shown instead of the details.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDetail), nameof(ShowPlaceholder))]
    public partial bool IsComposing { get; set; }

    /// <summary>The new issue's title.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateIssueCommand))]
    public partial string NewTitle { get; set; } = "";

    /// <summary>The new issue's description.</summary>
    [ObservableProperty]
    public partial string NewBody { get; set; } = "";

    /// <summary>The new issue's labels, comma-separated.</summary>
    [ObservableProperty]
    public partial string NewLabels { get; set; } = "";

    /// <summary>Whether the details pane is shown.</summary>
    public bool ShowDetail => Detail is not null && !IsComposing;

    /// <summary>Whether to show the "select an issue" hint (neither details nor the form).</summary>
    public bool ShowPlaceholder => Detail is null && !IsComposing;

    /// <summary>Width of the issue list, in pixels; shared by every repository and saved in the settings.</summary>
    public double ListWidth {
        get => _services.Settings.IssueListWidth;
        set {
            if (_services.Settings.IssueListWidth != value) {
                _services.Settings.IssueListWidth = value;
                _services.SaveSettings();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>The state button's text.</summary>
    public string ToggleStateText => Detail?.Issue.IsOpen == false ? "Reopen" : "Close";

    /// <summary>Loads the list if it hasn't been loaded yet.</summary>
    public Task EnsureLoadedAsync() => IsLoaded ? Task.CompletedTask : RefreshAsync();

    /// <summary>
    /// Reloads the list (and the shown issue) if the tab has been opened; used after API changes.
    /// <paramref name="changed"/> is the created or updated issue, merged in while GitHub's list catches up.
    /// </summary>
    public Task ReloadIfLoadedAsync(IssueSummary? changed = null) =>
        IsLoaded ? ReloadAsync(changed, SelectedIssue?.Id) : Task.CompletedTask;

    /// <summary>Finds the tracker and reloads the list, keeping the selection where possible.</summary>
    [RelayCommand]
    public Task RefreshAsync() => ReloadAsync(null, SelectedIssue?.Id);

    /// <summary>
    /// Reloads the list, then selects <paramref name="selectId"/>. <paramref name="changed"/> is an issue
    /// this app just created or changed: GitHub's list can lag a few seconds behind, so it is merged in.
    /// </summary>
    private async Task ReloadAsync(IssueSummary? changed, string? selectId) {
        IsLoaded = true;
        IsLoading = true;
        try {
            _provider = await _services.Issues.GetProviderAsync(_repo.Model);
            HasTracker = _provider is not null;
            if (_provider is null) {
                Items.Clear();
                StatusText = "This repository's remotes don't point at a supported issue tracker (GitHub).";
                return;
            }

            IReadOnlyList<IssueSummary> issues = await _provider.ListAsync(new IssueQuery(StateFilter, SearchText, ListSize));
            RepoViewModel.Replace(Items, issues);
            if (changed is not null) {
                MergeChanged(changed);
            }
            string which = StateFilter == IssueStateFilter.All ? "" : StateFilter.ToString().ToLowerInvariant() + " ";
            string account = _provider.SignedInAs is { } who ? $"signed in as {who}" : "not signed in (public access)";
            int count = Items.Count;
            StatusText = $"{_provider.TrackerName} · {_provider.ProjectName} · {count}{(count >= ListSize ? "+" : "")} {which}issue{(count == 1 ? "" : "s")} · {account}";
            IssueSummary? reselect = Items.FirstOrDefault(i => i.Id == selectId);
            if (Equals(reselect, SelectedIssue)) {
                await LoadDetailAsync(reselect);
            } else {
                SelectedIssue = reselect;
            }
        } catch (IssueTrackerException ex) {
            Items.Clear();
            StatusText = ex.Message;
        } finally {
            IsLoading = false;
        }
    }

    /// <summary>Shows, updates or removes an issue just changed here, as the current filter dictates.</summary>
    private void MergeChanged(IssueSummary issue) {
        int index = Items.ToList().FindIndex(i => i.Id == issue.Id);
        bool matches = StateFilter switch {
            IssueStateFilter.Open => issue.IsOpen,
            IssueStateFilter.Closed => !issue.IsOpen,
            _ => true,
        };
        if (!matches) {
            if (index >= 0) {
                Items.RemoveAt(index);
            }
        } else if (index >= 0) {
            Items[index] = issue;
        } else if (string.IsNullOrWhiteSpace(SearchText)) {
            // Without a search, the list is newest-updated first, and this issue was just updated.
            Items.Insert(0, issue);
        }
    }

    /// <summary>Loads the description and comments of <paramref name="issue"/>.</summary>
    private async Task LoadDetailAsync(IssueSummary? issue) {
        int version = ++_detailVersion;
        if (issue is null || _provider is null) {
            Detail = null;
            return;
        }
        try {
            IssueDetail detail = await _provider.GetAsync(issue.Id);
            if (version == _detailVersion) {
                Detail = detail;
            }
        } catch (IssueTrackerException ex) {
            if (version == _detailVersion) {
                Detail = null;
                StatusText = ex.Message;
            }
        }
    }

    /// <summary>Opens the selected issue, or the tracker's issue list, in the browser.</summary>
    [RelayCommand(CanExecute = nameof(HasTracker))]
    private void OpenInBrowser() {
        string? url = SelectedIssue?.Url ?? _provider?.WebUrl;
        if (!string.IsNullOrEmpty(url)) {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
        }
    }

    /// <summary>Shows an empty new-issue form.</summary>
    [RelayCommand(CanExecute = nameof(HasTracker))]
    private void StartNewIssue() {
        NewTitle = "";
        NewBody = "";
        NewLabels = "";
        IsComposing = true;
    }

    /// <summary>Hides the new-issue form.</summary>
    [RelayCommand]
    private void CancelNewIssue() => IsComposing = false;

    /// <summary>Creates the issue in the form, then shows it.</summary>
    [RelayCommand(CanExecute = nameof(CanCreateIssue))]
    private async Task CreateIssueAsync() {
        IReadOnlyList<string> labels = NewLabels.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        IssueSummary? created = await WriteAsync("New issue", p => p.CreateAsync(new NewIssue(NewTitle.Trim(), NewBody, labels)));
        if (created is null) {
            return;
        }
        _services.Log.Info($"[{_repo.Name}] Created issue {created.Key}: {created.Title}");
        IsComposing = false;
        if (StateFilter == IssueStateFilter.Closed) {
            StateFilter = IssueStateFilter.Open;
        }
        await ReloadAsync(created, created.Id);
    }

    /// <summary>Posts the written comment on the shown issue.</summary>
    [RelayCommand(CanExecute = nameof(CanAddComment))]
    private async Task AddCommentAsync() {
        IssueSummary issue = Detail!.Issue;
        IssueComment? comment = await WriteAsync("Comment", p => p.AddCommentAsync(issue.Id, NewCommentText));
        if (comment is null) {
            return;
        }
        _services.Log.Info($"[{_repo.Name}] Commented on issue {issue.Key}.");
        NewCommentText = "";
        await LoadDetailAsync(SelectedIssue);
    }

    /// <summary>Closes the shown issue, or reopens it if closed.</summary>
    [RelayCommand(CanExecute = nameof(CanToggleState))]
    private async Task ToggleStateAsync() {
        IssueSummary issue = Detail!.Issue;
        IssueState target = issue.IsOpen ? IssueState.Closed : IssueState.Open;
        IssueSummary? updated = await WriteAsync(target == IssueState.Closed ? "Close issue" : "Reopen issue", p => p.SetStateAsync(issue.Id, target));
        if (updated is null) {
            return;
        }
        _services.Log.Info($"[{_repo.Name}] {(target == IssueState.Closed ? "Closed" : "Reopened")} issue {issue.Key}.");
        await ReloadAsync(updated, updated.Id);
    }

    /// <summary>Creates a branch named after the selected issue and switches to it.</summary>
    [RelayCommand(CanExecute = nameof(CanCreateBranch))]
    private async Task CreateBranchAsync() {
        IssueSummary issue = SelectedIssue!;
        string? name = await _services.Dialogs.PromptAsync("Branch from issue",
            $"Create a branch from HEAD for {issue.Key} {issue.Title} and switch to it.\n\nBranch name:", IssueBranchName.For(issue));
        if (string.IsNullOrWhiteSpace(name)) {
            return;
        }
        name = name.Trim();
        if (!await _services.Git.IsValidBranchNameAsync(_repo.Path, name)) {
            await _services.Dialogs.ShowMessageAsync("Branch from issue", $"\"{name}\" is not a valid branch name.");
            return;
        }
        await _repo.RunActionAsync("Create branch", () => _services.Git.CreateBranchAsync(_repo.Path, name, null, checkout: true), interactive: true);
    }

    /// <summary>Runs a change on the tracker, reporting a failure in a dialog; returns null if it failed.</summary>
    private async Task<T?> WriteAsync<T>(string title, Func<IIssueProvider, Task<T>> action) where T : class {
        if (_provider is null) {
            return null;
        }
        IsLoading = true;
        try {
            return await action(_provider);
        } catch (IssueTrackerException ex) {
            _services.Log.Error($"[{_repo.Name}] {title} failed: {ex.Message}");
            await _services.Dialogs.ShowMessageAsync($"{title} failed", ex.Message);
            return null;
        } finally {
            IsLoading = false;
        }
    }

    /// <summary>A new issue needs a title.</summary>
    private bool CanCreateIssue() => !IsLoading && !string.IsNullOrWhiteSpace(NewTitle);

    /// <summary>A comment needs an issue and some text.</summary>
    private bool CanAddComment() => !IsLoading && Detail is not null && !string.IsNullOrWhiteSpace(NewCommentText);

    /// <summary>Closing or reopening needs a shown issue.</summary>
    private bool CanToggleState() => !IsLoading && Detail is not null;

    /// <summary>A branch needs a selected issue.</summary>
    private bool CanCreateBranch() => SelectedIssue is not null;

    /// <summary>Shows the newly selected issue's details.</summary>
    partial void OnSelectedIssueChanged(IssueSummary? value) {
        if (value is not null) {
            IsComposing = false;
        }
        _ = LoadDetailAsync(value);
    }

    /// <summary>Prepares the shown issue's description and comments for display.</summary>
    partial void OnDetailChanged(IssueDetail? value) {
        if (value is null || _provider is null) {
            DetailBody = "";
            DetailComments = [];
            return;
        }
        DetailBody = string.IsNullOrWhiteSpace(value.Body) ? "*No description.*" : _provider.ToDisplayMarkdown(value.Body);
        DetailComments = value.Comments.Select(c => new IssueCommentItem(c.Header, _provider.ToDisplayMarkdown(c.Body))).ToList();
    }

    /// <summary>Reloads when the state filter changes.</summary>
    partial void OnStateFilterChanged(IssueStateFilter value) {
        if (IsLoaded) {
            _ = RefreshAsync();
        }
    }
}
