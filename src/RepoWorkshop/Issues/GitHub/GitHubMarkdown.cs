using System;
using System.Text;
using System.Text.RegularExpressions;

namespace RepoWorkshop.Issues.GitHub;

/// <summary>
/// Prepares GitHub issue text for display the way GitHub's own pages show it: <c>#123</c> links to
/// that issue or pull request, <c>@user</c> to the profile, and every line break is kept (GitHub
/// renders issue text with hard line breaks). Code (fenced blocks and inline spans), existing
/// links and URLs are left alone.
/// </summary>
public static partial class GitHubMarkdown {
    /// <summary>Converts GitHub issue or comment text into Markdown for display.</summary>
    public static string ToDisplayMarkdown(string markdown, GitHubRemote remote) {
        StringBuilder sb = new(markdown.Length + 64);
        string? fence = null;
        string[] lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (int i = 0; i < lines.Length; i++) {
            if (i > 0) {
                sb.Append('\n');
            }
            string line = lines[i];
            Match fenceMatch = Fence().Match(line);
            if (fence is null && fenceMatch.Success) {
                fence = fenceMatch.Groups["fence"].Value;
                sb.Append(line);
            } else if (fence is not null) {
                if (fenceMatch.Success && fenceMatch.Groups["fence"].Value.StartsWith(fence, StringComparison.Ordinal)
                    && line.Trim().TrimStart(fence[0]).Length == 0) {
                    fence = null;
                }
                sb.Append(line);
            } else {
                AppendLinked(sb, line, remote);
                bool nextHasText = i + 1 < lines.Length && !string.IsNullOrWhiteSpace(lines[i + 1]);
                if (nextHasText && !string.IsNullOrWhiteSpace(line) && !line.EndsWith("  ", StringComparison.Ordinal)
                    && !line.EndsWith('\\') && !Fence().IsMatch(lines[i + 1])) {
                    // A hard line break, as GitHub shows a single newline in issue text.
                    sb.Append("  ");
                }
            }
        }
        return sb.ToString();
    }

    /// <summary>Appends one line, linking references outside its protected spans (code, links, URLs).</summary>
    private static void AppendLinked(StringBuilder sb, string line, GitHubRemote remote) {
        int pos = 0;
        foreach (Match span in Protected().Matches(line)) {
            sb.Append(LinkText(line[pos..span.Index], remote));
            sb.Append(span.Value);
            pos = span.Index + span.Length;
        }
        sb.Append(LinkText(line[pos..], remote));
    }

    /// <summary>Links references in plain text.</summary>
    private static string LinkText(string text, GitHubRemote remote) {
        if (text.Length == 0) {
            return text;
        }
        text = IssueReference().Replace(text, m => $"[#{m.Groups[1].Value}]({remote.WebUrl}/issues/{m.Groups[1].Value})");
        return UserReference().Replace(text, m => $"[@{m.Groups[1].Value}](https://{remote.Host}/{m.Groups[1].Value})");
    }

    /// <summary>A code fence opening or closing line (``` or ~~~, up to three spaces of indent).</summary>
    [GeneratedRegex(@"^ {0,3}(?<fence>`{3,}|~{3,})")]
    private static partial Regex Fence();

    /// <summary>Spans to leave untouched: inline code, Markdown links and images, autolinks and bare URLs.</summary>
    [GeneratedRegex(@"(`+).*?\1|!?\[[^\]]*\]\([^)]*\)|<[a-zA-Z][^>\s]*>|https?://\S+")]
    private static partial Regex Protected();

    /// <summary>#123 not preceded by a word character, slash, ampersand or another #.</summary>
    [GeneratedRegex(@"(?<![\w/&#])#(\d+)\b")]
    private static partial Regex IssueReference();

    /// <summary>@user (GitHub user names: letters, digits and single dashes) not preceded by a word character, slash, dot or @.</summary>
    [GeneratedRegex(@"(?<![\w/.@`])@([A-Za-z0-9](?:[A-Za-z0-9]|-(?=[A-Za-z0-9])){0,38})\b")]
    private static partial Regex UserReference();
}
