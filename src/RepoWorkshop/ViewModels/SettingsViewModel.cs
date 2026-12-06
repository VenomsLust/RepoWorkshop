using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RepoWorkshop.Models;
using RepoWorkshop.Services;

namespace RepoWorkshop.ViewModels;

/// <summary>The settings window: an editable copy of the settings, applied only when saved.</summary>
public partial class SettingsViewModel : ViewModelBase {
    /// <summary>Shows the file picker.</summary>
    private readonly IDialogService _dialogs;

    /// <summary>Signs in to and out of GitHub (applied immediately, not on Save).</summary>
    private readonly GitHubAccountService _gitHub;

    /// <summary>Copies the current values from <paramref name="settings"/>.</summary>
    public SettingsViewModel(AppSettings settings, IDialogService dialogs, GitHubAccountService gitHub) {
        _dialogs = dialogs;
        _gitHub = gitHub;
        WinMergePath = settings.WinMergePath ?? "";
        CompareFromMergeBase = settings.CompareFromMergeBase;
        Theme = settings.Theme;
        ApiEnabled = settings.ApiEnabled;
        DetectedWinMergePath = WinMergeService.Detect() ?? "(not found)";
    }

    /// <summary>Explicit WinMerge path; empty to auto-detect.</summary>
    [ObservableProperty]
    public partial string WinMergePath { get; set; }

    /// <summary>Compare branches from their merge base.</summary>
    [ObservableProperty]
    public partial bool CompareFromMergeBase { get; set; }

    /// <summary>The selected theme.</summary>
    [ObservableProperty]
    public partial string Theme { get; set; }

    /// <summary>Whether the named-pipe API is enabled.</summary>
    [ObservableProperty]
    public partial bool ApiEnabled { get; set; }

    /// <summary>The GitHub account selected in the accounts list.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignOutOfGitHubCommand))]
    public partial string? SelectedGitHubAccount { get; set; }

    /// <summary>Whether a GitHub account operation is running.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInToGitHubCommand))]
    [NotifyCanExecuteChangedFor(nameof(SignOutOfGitHubCommand))]
    public partial bool IsGitHubBusy { get; set; }

    /// <summary>A line describing the GitHub sign-in state.</summary>
    [ObservableProperty]
    public partial string GitHubStatus { get; set; } = "Checking GitHub accounts…";

    /// <summary>The GitHub accounts Git Credential Manager has credentials for.</summary>
    public ObservableCollection<string> GitHubAccounts { get; } = [];

    /// <summary>The auto-detected WinMerge path, shown as a hint.</summary>
    public string DetectedWinMergePath { get; }

    /// <summary>The theme choices.</summary>
    public string[] Themes { get; } = ["Dark", "Light", "System"];

    /// <summary>Copies the edited values back into <paramref name="settings"/>.</summary>
    public void Apply(AppSettings settings) {
        settings.WinMergePath = string.IsNullOrWhiteSpace(WinMergePath) ? null : WinMergePath.Trim();
        settings.CompareFromMergeBase = CompareFromMergeBase;
        settings.Theme = Theme;
        settings.ApiEnabled = ApiEnabled;
    }

    /// <summary>Reloads the GitHub accounts list from Git Credential Manager.</summary>
    public async Task LoadGitHubAccountsAsync() {
        IReadOnlyList<string>? accounts = await _gitHub.ListAccountsAsync();
        GitHubAccounts.Clear();
        if (accounts is null) {
            GitHubStatus = "Git Credential Manager was not found. It comes with Git for Windows; reinstall Git to get it.";
            return;
        }
        foreach (string account in accounts) {
            GitHubAccounts.Add(account);
        }
        SelectedGitHubAccount = accounts.Count > 0 ? accounts[0] : null;
        GitHubStatus = accounts.Count switch {
            0 => "Not signed in to GitHub. Fetch, pull and push to private GitHub repositories will ask you to sign in.",
            1 => $"Signed in as {accounts[0]}.",
            _ => $"Signed in to {accounts.Count} GitHub accounts; git picks the one that has access to each repository.",
        };
    }

    /// <summary>Lets the user pick WinMergeU.exe.</summary>
    [RelayCommand]
    private async Task BrowseWinMergeAsync() {
        string? path = await _dialogs.PickFileAsync("Locate WinMergeU.exe", "WinMerge", "WinMergeU.exe", "*.exe");
        if (path is not null) {
            WinMergePath = path;
        }
    }

    /// <summary>Opens GitHub's sign-in (through Git Credential Manager), then refreshes the list.</summary>
    [RelayCommand(CanExecute = nameof(CanSignInToGitHub))]
    private async Task SignInToGitHubAsync() {
        IsGitHubBusy = true;
        GitHubStatus = "Finish signing in in the window or browser that opened…";
        try {
            GitResult result = await _gitHub.SignInAsync();
            await LoadGitHubAccountsAsync();
            if (!result.Success) {
                GitHubStatus = $"Sign-in didn't complete: {(result.Message.Length > 0 ? result.Message : "cancelled")}";
            }
        } finally {
            IsGitHubBusy = false;
        }
    }

    /// <summary>Removes the selected account's stored credentials, then refreshes the list.</summary>
    [RelayCommand(CanExecute = nameof(CanSignOutOfGitHub))]
    private async Task SignOutOfGitHubAsync() {
        if (SelectedGitHubAccount is not string account) {
            return;
        }
        IsGitHubBusy = true;
        try {
            GitResult result = await _gitHub.SignOutAsync(account);
            await LoadGitHubAccountsAsync();
            if (!result.Success) {
                GitHubStatus = $"Couldn't sign out of {account}: {result.Message}";
            }
        } finally {
            IsGitHubBusy = false;
        }
    }

    /// <summary>Sign-in is available while no other account operation runs.</summary>
    private bool CanSignInToGitHub() => !IsGitHubBusy;

    /// <summary>Sign-out needs a selected account and no other account operation running.</summary>
    private bool CanSignOutOfGitHub() => !IsGitHubBusy && SelectedGitHubAccount is not null;
}
