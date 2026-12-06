namespace RepoWorkshop.Issues;

/// <summary>Why an issue tracker request failed.</summary>
public enum IssueTrackerErrorKind {
    /// <summary>The tracker needs a sign-in (or one with access) to do this.</summary>
    AuthRequired,

    /// <summary>The issue or repository doesn't exist (or isn't visible).</summary>
    NotFound,

    /// <summary>Too many requests; try again later.</summary>
    RateLimited,

    /// <summary>The tracker rejected the request's content.</summary>
    Invalid,

    /// <summary>Network problems or anything else.</summary>
    Other,
}
