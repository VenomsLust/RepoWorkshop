using System.Text;

namespace RepoWorkshop.Issues;

/// <summary>Suggests branch names for issues, like "12-fix-login-crash" or "PROJ-12-fix-login-crash".</summary>
public static class IssueBranchName {
    /// <summary>The longest title part kept in a suggested name.</summary>
    private const int MaxSlugLength = 40;

    /// <summary>A branch name made from the issue's key and title.</summary>
    public static string For(IssueSummary issue) {
        string key = issue.Key.TrimStart('#');
        string slug = Slug(issue.Title);
        return slug.Length == 0 ? key : $"{key}-{slug}";
    }

    /// <summary>Lower-case letters and digits from <paramref name="text"/>, other runs replaced by single dashes.</summary>
    internal static string Slug(string text) {
        StringBuilder sb = new();
        bool dash = false;
        foreach (char c in text.ToLowerInvariant()) {
            if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9')) {
                if (dash && sb.Length > 0) {
                    sb.Append('-');
                }
                sb.Append(c);
                dash = false;
                if (sb.Length >= MaxSlugLength) {
                    break;
                }
            } else {
                dash = true;
            }
        }
        return sb.ToString().TrimEnd('-');
    }
}
