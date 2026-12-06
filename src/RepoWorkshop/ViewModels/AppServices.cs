using System;
using RepoWorkshop.Issues;
using RepoWorkshop.Models;
using RepoWorkshop.Services;

namespace RepoWorkshop.ViewModels;

/// <summary>The shared services handed to every view model.</summary>
public sealed class AppServices {
    /// <summary>Persists <see cref="Settings"/>.</summary>
    private readonly SettingsStore _store;

    /// <summary>Bundles the app's services.</summary>
    public AppServices(
        SettingsStore store,
        AppSettings settings,
        GitService git,
        WinMergeService winMerge,
        DiffService diff,
        GitHubAccountService gitHub,
        IssueTrackerService issues,
        UpdateService updates,
        LogService log,
        IDialogService dialogs) {
        _store = store;
        Settings = settings;
        Git = git;
        WinMerge = winMerge;
        Diff = diff;
        GitHub = gitHub;
        Issues = issues;
        Updates = updates;
        Log = log;
        Dialogs = dialogs;
    }

    /// <summary>The app's settings and projects; call <see cref="SaveSettings"/> after changing them.</summary>
    public AppSettings Settings { get; }

    /// <summary>Runs git.</summary>
    public GitService Git { get; }

    /// <summary>Locates and launches WinMerge.</summary>
    public WinMergeService WinMerge { get; }

    /// <summary>Opens file and revision comparisons in WinMerge.</summary>
    public DiffService Diff { get; }

    /// <summary>GitHub sign-in through Git Credential Manager.</summary>
    public GitHubAccountService GitHub { get; }

    /// <summary>Finds each repository's issue tracker.</summary>
    public IssueTrackerService Issues { get; }

    /// <summary>Checks for and installs new releases.</summary>
    public UpdateService Updates { get; }

    /// <summary>The output log.</summary>
    public LogService Log { get; }

    /// <summary>Dialogs and pickers.</summary>
    public IDialogService Dialogs { get; }

    /// <summary>Saves <see cref="Settings"/>, logging (rather than throwing) on failure.</summary>
    public void SaveSettings() {
        try {
            _store.Save(Settings);
        } catch (Exception ex) {
            Log.Error($"Could not save settings to {_store.FilePath}: {ex.Message}");
        }
    }
}
