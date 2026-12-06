namespace RepoWorkshop.Issues;

/// <summary>Whether an issue is still being worked on. Trackers with richer workflows map onto these two.</summary>
public enum IssueState {
    /// <summary>Open (or any not-done workflow status).</summary>
    Open,

    /// <summary>Closed, resolved or done.</summary>
    Closed,
}
