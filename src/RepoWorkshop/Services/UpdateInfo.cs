using System;

namespace RepoWorkshop.Services;

/// <summary>A published release of Repo Workshop.</summary>
/// <param name="Version">The release version.</param>
/// <param name="ReleaseUrl">The release's page on GitHub (release notes).</param>
/// <param name="InstallerName">The installer's file name, or null when the release has no installer.</param>
/// <param name="InstallerUrl">Where to download the installer, or null when the release has no installer.</param>
/// <param name="InstallerSize">The installer's size in bytes, or 0 when unknown.</param>
/// <param name="InstallerSha256">The installer's SHA-256 digest as lowercase hex, or null when GitHub didn't give one.</param>
public sealed record UpdateInfo(
    Version Version,
    string ReleaseUrl,
    string? InstallerName,
    Uri? InstallerUrl,
    long InstallerSize,
    string? InstallerSha256) {
    /// <summary>The version as text, e.g. "1.3.0".</summary>
    public string VersionText => Version.ToString(3);

    /// <summary>Whether the release has an installer to download.</summary>
    public bool CanInstall => InstallerName is not null && InstallerUrl is not null;
}
