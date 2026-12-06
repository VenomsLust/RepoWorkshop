using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace RepoWorkshop.Services;

/// <summary>The running app's version.</summary>
public static class AppVersion {
    /// <summary>The version a build reports when it wasn't built from a release tag.</summary>
    private static readonly Version DevelopmentVersion = new(0, 0, 0);

    /// <summary>The version as text, e.g. "1.2.0".</summary>
    public static string Text { get; } =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";

    /// <summary>The version, as major.minor.build.</summary>
    public static Version Current { get; } = TryParse(Text, out Version? version) ? version : DevelopmentVersion;

    /// <summary>Whether this is a local build rather than a release (it reports 0.0.0).</summary>
    public static bool IsDevelopmentBuild => Current == DevelopmentVersion;

    /// <summary>
    /// Parses "1.2.0", "v1.2" or "1.2.0-beta.1" into a three-part version (pre-release and build suffixes are ignored).
    /// </summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out Version? version) {
        version = null;
        if (string.IsNullOrWhiteSpace(text)) {
            return false;
        }
        string number = text.Trim().TrimStart('v', 'V');
        int suffix = number.IndexOfAny(['-', '+']);
        if (suffix >= 0) {
            number = number[..suffix];
        }
        if (!Version.TryParse(number, out Version? parsed)) {
            return false;
        }
        version = new Version(parsed.Major, parsed.Minor, Math.Max(parsed.Build, 0));
        return true;
    }
}
