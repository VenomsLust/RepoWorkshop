using System;

namespace RepoWorkshop.Issues;

/// <summary>An issue tracker request failed; the message is meant for the user.</summary>
public sealed class IssueTrackerException : Exception {
    /// <summary>Creates the error.</summary>
    public IssueTrackerException(IssueTrackerErrorKind kind, string message, Exception? inner = null) : base(message, inner) {
        Kind = kind;
    }

    /// <summary>What went wrong.</summary>
    public IssueTrackerErrorKind Kind { get; }
}
