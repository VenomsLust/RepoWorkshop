using System;
using System.Text.Json.Nodes;
using RepoWorkshop.Services;

namespace RepoWorkshop.Tests;

/// <summary>Reading GitHub releases and comparing versions for the update check.</summary>
public class UpdateServiceTests {
    /// <summary>An abbreviated release as GitHub's latest-release endpoint returns it.</summary>
    private const string Release = """
        {
          "tag_name": "v1.3.0",
          "html_url": "https://github.com/VenomsLust/RepoWorkshop/releases/tag/v1.3.0",
          "assets": [
            {
              "name": "RepoWorkshop-1.3.0-win-x64.zip",
              "size": 100,
              "browser_download_url": "https://github.com/VenomsLust/RepoWorkshop/releases/download/v1.3.0/RepoWorkshop-1.3.0-win-x64.zip"
            },
            {
              "name": "RepoWorkshop-1.3.0-setup.exe",
              "size": 12345,
              "digest": "sha256:ABCDEF0123",
              "browser_download_url": "https://github.com/VenomsLust/RepoWorkshop/releases/download/v1.3.0/RepoWorkshop-1.3.0-setup.exe"
            }
          ]
        }
        """;

    /// <summary>The version, page and setup asset (with its size and digest) are read.</summary>
    [Fact]
    public void ParsesReleaseAndPicksInstaller() {
        UpdateInfo? update = UpdateService.ParseRelease(JsonNode.Parse(Release));

        Assert.NotNull(update);
        Assert.Equal(new Version(1, 3, 0), update.Version);
        Assert.Equal("1.3.0", update.VersionText);
        Assert.Equal("https://github.com/VenomsLust/RepoWorkshop/releases/tag/v1.3.0", update.ReleaseUrl);
        Assert.True(update.CanInstall);
        Assert.Equal("RepoWorkshop-1.3.0-setup.exe", update.InstallerName);
        Assert.Equal(12345, update.InstallerSize);
        Assert.Equal("abcdef0123", update.InstallerSha256);
    }

    /// <summary>A release without a setup asset can still be reported, but not installed.</summary>
    [Fact]
    public void ReleaseWithoutInstallerCannotInstall() {
        UpdateInfo? update = UpdateService.ParseRelease(JsonNode.Parse("""{ "tag_name": "v2.0.0", "assets": [] }"""));

        Assert.NotNull(update);
        Assert.False(update.CanInstall);
        Assert.Equal(UpdateService.ReleasesUrl, update.ReleaseUrl);
    }

    /// <summary>An installer hosted anywhere but github.com over HTTPS is ignored.</summary>
    [Theory]
    [InlineData("http://github.com/x/RepoWorkshop-2.0.0-setup.exe")]
    [InlineData("https://example.com/RepoWorkshop-2.0.0-setup.exe")]
    public void IgnoresInstallerFromElsewhere(string url) {
        JsonObject release = new() {
            ["tag_name"] = "v2.0.0",
            ["assets"] = new JsonArray(new JsonObject {
                ["name"] = "RepoWorkshop-2.0.0-setup.exe",
                ["browser_download_url"] = url,
            }),
        };

        UpdateInfo? update = UpdateService.ParseRelease(release);

        Assert.NotNull(update);
        Assert.False(update.CanInstall);
    }

    /// <summary>A tag that isn't a version gives no release.</summary>
    [Fact]
    public void IgnoresNonVersionTag() {
        Assert.Null(UpdateService.ParseRelease(JsonNode.Parse("""{ "tag_name": "nightly" }""")));
    }

    /// <summary>Tags and version strings parse to three-part versions.</summary>
    [Theory]
    [InlineData("v1.2.0", 1, 2, 0)]
    [InlineData("1.2", 1, 2, 0)]
    [InlineData("V10.0.3", 10, 0, 3)]
    [InlineData("1.3.0-beta.1", 1, 3, 0)]
    [InlineData("1.2.0+abc123", 1, 2, 0)]
    public void ParsesVersions(string text, int major, int minor, int build) {
        Assert.True(AppVersion.TryParse(text, out Version? version));
        Assert.Equal(new Version(major, minor, build), version);
    }

    /// <summary>Versions compare numerically, and "1.2" equals "1.2.0".</summary>
    [Fact]
    public void ComparesVersions() {
        Assert.True(AppVersion.TryParse("v1.10.0", out Version? newer));
        Assert.True(AppVersion.TryParse("1.9.5", out Version? older));
        Assert.True(AppVersion.TryParse("1.2", out Version? short12));
        Assert.True(AppVersion.TryParse("1.2.0", out Version? full12));

        Assert.True(newer > older);
        Assert.Equal(full12, short12);
    }

    /// <summary>Text that isn't a version is rejected.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("latest")]
    [InlineData(null)]
    public void RejectsNonVersions(string? text) {
        Assert.False(AppVersion.TryParse(text, out _));
    }

    /// <summary>Test builds aren't built from a tag, so they count as development builds.</summary>
    [Fact]
    public void LocalBuildIsDevelopmentBuild() {
        Assert.Equal("0.0.0", AppVersion.Text);
        Assert.True(AppVersion.IsDevelopmentBuild);
    }
}
