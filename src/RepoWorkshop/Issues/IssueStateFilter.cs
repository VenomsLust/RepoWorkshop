namespace RepoWorkshop.Issues;

/// <summary>Which issues a list shows.</summary>
public enum IssueStateFilter {
    /// <summary>Only open issues.</summary>
    Open,

    /// <summary>Only closed issues.</summary>
    Closed,

    /// <summary>Open and closed issues.</summary>
    All,
}
