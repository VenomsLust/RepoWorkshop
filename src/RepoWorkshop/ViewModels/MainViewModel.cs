using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RepoWorkshop.Models;
using RepoWorkshop.Services;

namespace RepoWorkshop.ViewModels;

/// <summary>The main window: the project list, status bar and output log.</summary>
public partial class MainViewModel : ViewModelBase {
    /// <summary>How long after startup the first background update check runs.</summary>
    private static readonly TimeSpan FirstUpdateCheckDelay = TimeSpan.FromSeconds(10);

    /// <summary>How often the background update check repeats while the app is open.</summary>
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(24);

    /// <summary>Shared app services.</summary>
    private readonly AppServices _services;

    /// <summary>Raised after settings are saved, so the app can start or stop the API server.</summary>
    public event Action? SettingsApplied;

    /// <summary>Raised when an update's installer has started, so the app can close for it.</summary>
    public event Action? ShutdownRequested;

    /// <summary>Loads the projects and restores the last selection.</summary>
    public MainViewModel(AppServices services) {
        _services = services;
        Projects = new ObservableCollection<ProjectViewModel>(
            services.Settings.Projects.Select(p => new ProjectViewModel(p, services)));
        SelectedProject = Projects.FirstOrDefault(p => p.Model.Id == services.Settings.LastProjectId) ?? Projects.FirstOrDefault();

        services.Log.EntryAdded += OnLogEntryAdded;
        UpdateWinMergeStatus();
    }

    /// <summary>All projects, in display order.</summary>
    public ObservableCollection<ProjectViewModel> Projects { get; }

    /// <summary>The output log.</summary>
    public ObservableCollection<LogEntry> LogEntries => _services.Log.Entries;

    /// <summary>The project shown on the right.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameProjectCommand), nameof(RemoveProjectCommand))]
    public partial ProjectViewModel? SelectedProject { get; set; }

    /// <summary>The latest status message, shown in the status bar.</summary>
    [ObservableProperty]
    public partial string StatusText { get; set; } = "Ready";

    /// <summary>Whether <see cref="StatusText"/> is an error.</summary>
    [ObservableProperty]
    public partial bool StatusIsError { get; set; }

    /// <summary>Which WinMerge is in use, shown in the status bar.</summary>
    [ObservableProperty]
    public partial string WinMergeStatus { get; set; } = "";

    /// <summary>Whether the output log panel is open.</summary>
    [ObservableProperty]
    public partial bool IsLogVisible { get; set; }

    /// <summary>Shown in the status bar, e.g. "API: on".</summary>
    [ObservableProperty]
    public partial string ApiStatus { get; set; } = "";

    /// <summary>A release newer than this one, if a check found one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowUpdateNotice), nameof(UpdateNoticeText), nameof(UpdateNoticeTip))]
    [NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand), nameof(DismissUpdateCommand))]
    public partial UpdateInfo? AvailableUpdate { get; set; }

    /// <summary>Whether an update is downloading or its installer is starting.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowUpdateNotice), nameof(UpdateNoticeText))]
    [NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand), nameof(DismissUpdateCommand))]
    public partial bool IsInstallingUpdate { get; set; }

    /// <summary>How much of the update has downloaded, 0 to 100.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UpdateNoticeText))]
    public partial int UpdateDownloadPercent { get; set; }

    /// <summary>Whether the status bar shows the update notice (hidden once dismissed, until a newer release).</summary>
    public bool ShowUpdateNotice => AvailableUpdate is { } update
        && (IsInstallingUpdate || update.VersionText != _services.Settings.DismissedUpdateVersion);

    /// <summary>The update notice, e.g. "Update to 1.3.0" or "Downloading 1.3.0… 40%".</summary>
    public string UpdateNoticeText => AvailableUpdate is not { } update ? ""
        : IsInstallingUpdate ? $"Downloading {update.VersionText}… {UpdateDownloadPercent}%"
        : $"Update to {update.VersionText}";

    /// <summary>The update notice's tooltip.</summary>
    public string UpdateNoticeTip => AvailableUpdate is not { } update ? ""
        : $"Repo Workshop {update.VersionText} is available (you have {AppVersion.Text}). Click to download and install it.";

    /// <summary>Whether a project is selected (enables rename/remove).</summary>
    private bool HasSelectedProject => SelectedProject is not null;

    /// <summary>Whether the update notice can be acted on.</summary>
    private bool CanActOnUpdate => AvailableUpdate is not null && !IsInstallingUpdate;

    /// <summary>Creates and saves a new, empty project.</summary>
    public ProjectViewModel CreateProject(string name) {
        ProjectModel model = new() { Name = name };
        _services.Settings.Projects.Add(model);
        _services.SaveSettings();

        ProjectViewModel project = new(model, _services);
        Projects.Add(project);
        return project;
    }

    /// <summary>Removes a project from the app (its repositories on disk are not touched).</summary>
    public void RemoveProject(ProjectViewModel project) {
        int index = Projects.IndexOf(project);
        Projects.Remove(project);
        project.DisposeRepos();
        _services.Settings.Projects.Remove(project.Model);
        _services.SaveSettings();
        if (SelectedProject is null || SelectedProject == project) {
            SelectedProject = Projects.Count == 0 ? null : Projects[Math.Min(index, Projects.Count - 1)];
        }
    }

    /// <summary>
    /// Checks for a newer release shortly after startup and then daily, while the setting is on. Development
    /// builds are skipped. Failures are ignored: the next check tries again, and Settings can check by hand.
    /// </summary>
    public async Task RunUpdateChecksAsync() {
        await Task.Delay(FirstUpdateCheckDelay);
        while (true) {
            if (_services.Settings.CheckForUpdates && !AppVersion.IsDevelopmentBuild && !IsInstallingUpdate) {
                try {
                    ShowUpdateIfNewer(await _services.Updates.GetLatestReleaseAsync());
                } catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException) {
                    // Offline or GitHub unavailable: stay quiet.
                }
            }
            await Task.Delay(UpdateCheckInterval);
        }
    }

    /// <summary>Shows the update notice when <paramref name="latest"/> is newer than this version, and hides it otherwise.</summary>
    public void ShowUpdateIfNewer(UpdateInfo? latest) {
        if (!IsInstallingUpdate) {
            AvailableUpdate = latest is not null && latest.Version > AppVersion.Current ? latest : null;
        }
    }

    /// <summary>
    /// Downloads the release's installer, starts it and closes the app. A release without an installer opens its page instead.
    /// </summary>
    public async Task DownloadAndInstallAsync(UpdateInfo update) {
        if (!update.CanInstall) {
            UpdateService.OpenInBrowser(update.ReleaseUrl);
            return;
        }
        AvailableUpdate = update;
        UpdateDownloadPercent = 0;
        IsInstallingUpdate = true;
        try {
            Progress<double> progress = new(fraction => UpdateDownloadPercent = (int)(fraction * 100));
            string installer = await _services.Updates.DownloadInstallerAsync(update, progress);
            _services.Log.Info($"Starting the Repo Workshop {update.VersionText} installer…");
            UpdateService.StartInstaller(installer);
            ShutdownRequested?.Invoke();
        } catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException
            or InvalidDataException or UnauthorizedAccessException or Win32Exception) {
            _services.Log.Error($"Couldn't install Repo Workshop {update.VersionText}: {ex.Message}");
            await _services.Dialogs.ShowMessageAsync("Update",
                $"Repo Workshop {update.VersionText} couldn't be installed:\n\n{ex.Message}\n\n"
                + $"You can download it yourself from {update.ReleaseUrl}");
        } finally {
            IsInstallingUpdate = false;
        }
    }

    /// <summary>Asks for a name and creates a project.</summary>
    [RelayCommand]
    private async Task AddProjectAsync() {
        string? name = await _services.Dialogs.PromptAsync("New project", "Project name:");
        if (!string.IsNullOrWhiteSpace(name)) {
            SelectedProject = CreateProject(name.Trim());
        }
    }

    /// <summary>Renames the selected project.</summary>
    [RelayCommand(CanExecute = nameof(HasSelectedProject))]
    private async Task RenameProjectAsync() {
        ProjectViewModel project = SelectedProject!;
        string? name = await _services.Dialogs.PromptAsync("Rename project", "Project name:", project.Name);
        if (string.IsNullOrWhiteSpace(name)) {
            return;
        }
        project.Name = name.Trim();
        _services.SaveSettings();
    }

    /// <summary>Removes the selected project after confirming.</summary>
    [RelayCommand(CanExecute = nameof(HasSelectedProject))]
    private async Task RemoveProjectAsync() {
        ProjectViewModel project = SelectedProject!;
        bool confirmed = await _services.Dialogs.ConfirmAsync("Remove project",
            $"Remove the project \"{project.Name}\"?\n\nThe repositories on disk are not affected.", "Remove");
        if (confirmed) {
            RemoveProject(project);
        }
    }

    /// <summary>Shows the settings window and applies the changes if saved.</summary>
    [RelayCommand]
    private async Task OpenSettingsAsync() {
        SettingsViewModel vm = new(_services.Settings, _services.Dialogs, _services.GitHub, _services.Updates);
        _ = vm.LoadGitHubAccountsAsync();
        bool saved = await _services.Dialogs.ShowSettingsAsync(vm);
        if (vm.HasChecked) {
            ShowUpdateIfNewer(vm.LatestRelease);
        }
        if (!saved) {
            return;
        }
        vm.Apply(_services.Settings);
        App.ApplyTheme(_services.Settings.Theme);
        _services.SaveSettings();
        UpdateWinMergeStatus();
        SettingsApplied?.Invoke();
        if (vm.InstallRequested && vm.LatestRelease is { } update) {
            await DownloadAndInstallAsync(update);
        }
    }

    /// <summary>Confirms, then downloads and installs the available update.</summary>
    [RelayCommand(CanExecute = nameof(CanActOnUpdate))]
    private async Task InstallUpdateAsync() {
        UpdateInfo update = AvailableUpdate!;
        bool confirmed = await _services.Dialogs.ConfirmAsync("Update Repo Workshop",
            $"Download Repo Workshop {update.VersionText} and run its installer?\n\n"
            + $"You have {AppVersion.Text}. Repo Workshop closes when the installer starts.", "Install");
        if (confirmed) {
            await DownloadAndInstallAsync(update);
        }
    }

    /// <summary>Hides the update notice until a newer release comes out.</summary>
    [RelayCommand(CanExecute = nameof(CanActOnUpdate))]
    private void DismissUpdate() {
        _services.Settings.DismissedUpdateVersion = AvailableUpdate!.VersionText;
        _services.SaveSettings();
        OnPropertyChanged(nameof(ShowUpdateNotice));
    }

    /// <summary>Empties the output log.</summary>
    [RelayCommand]
    private void ClearLog() => _services.Log.Entries.Clear();

    /// <summary>Refreshes <see cref="WinMergeStatus"/>.</summary>
    private void UpdateWinMergeStatus() {
        string? exe = _services.WinMerge.ResolveExecutable();
        WinMergeStatus = exe is null ? "WinMerge: not found" : $"WinMerge: {exe}";
    }

    /// <summary>Shows the latest non-command log entry in the status bar.</summary>
    private void OnLogEntryAdded(LogEntry entry) {
        if (entry.Level != LogLevel.Command) {
            StatusText = entry.Text.Split('\n')[0];
            StatusIsError = entry.IsError;
        }
    }

    /// <summary>Remembers the selection and loads the project's repositories the first time it is shown.</summary>
    partial void OnSelectedProjectChanged(ProjectViewModel? value) {
        _services.Settings.LastProjectId = value?.Model.Id;
        _services.SaveSettings();
        _ = value?.ActivateAsync();
    }
}
