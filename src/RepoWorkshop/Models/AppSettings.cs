using System;
using System.Collections.Generic;

namespace RepoWorkshop.Models;

/// <summary>Everything Repo Workshop saves between sessions.</summary>
public sealed class AppSettings {
    /// <summary>Explicit path to WinMergeU.exe; auto-detected when empty.</summary>
    public string? WinMergePath { get; set; }

    /// <summary>When comparing branches, diff from their merge base rather than tip-to-tip.</summary>
    public bool CompareFromMergeBase { get; set; } = true;

    /// <summary>"Dark", "Light" or "System".</summary>
    public string Theme { get; set; } = "Dark";

    /// <summary>Whether the named-pipe API (used by the rw command and LLM agents) is running.</summary>
    public bool ApiEnabled { get; set; } = true;

    /// <summary>Whether to look for a newer release in the background and show a notice in the status bar.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>A release version whose status-bar notice the user hid; newer releases show it again.</summary>
    public string? DismissedUpdateVersion { get; set; }

    /// <summary>The main window's size, position and maximized state when the app last closed.</summary>
    public WindowPlacement? MainWindow { get; set; }

    /// <summary>Whether the Changed files panel is shown beside the Branches, Changes and Stashes tabs.</summary>
    public bool ShowChangedFilesPanel { get; set; } = true;

    /// <summary>Width of the Changed files panel, in pixels.</summary>
    public double ChangedFilesPanelWidth { get; set; } = 340;

    /// <summary>Width of the issue list on the Issues tab, in pixels.</summary>
    public double IssueListWidth { get; set; } = 380;

    /// <summary>The project selected when the app last closed.</summary>
    public Guid? LastProjectId { get; set; }

    /// <summary>All projects, in display order.</summary>
    public List<ProjectModel> Projects { get; set; } = [];
}
