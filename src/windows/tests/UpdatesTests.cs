using System;
using Xunit;

namespace EyeCareReminder.Tests
{
    /// <summary>Same cases as src/linux/tests/test_updates.py.</summary>
    public class UpdatesTests
    {
        private const string Digest = "sha256:0123456789ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef";

        private static string Release(string tag = "v1.6.0", bool draft = false, bool prerelease = false,
            string assetName = "eye-care-reminder-1.6.0-windows-x64.msi", string digest = Digest) =>
            "{\"tag_name\": \"" + tag + "\", \"draft\": " + (draft ? "true" : "false") +
            ", \"prerelease\": " + (prerelease ? "true" : "false") + ", \"body\": \"notes\", \"assets\": [" +
            "{\"name\": \"eye-care-reminder-1.6.0-linux.bin\", \"browser_download_url\": " +
            "\"https://github.com/ruester/eye-care-reminder/releases/download/v1.6.0/eye-care-reminder-1.6.0-linux.bin\"}," +
            "{\"name\": \"" + assetName + "\", \"digest\": " + (digest == null ? "null" : "\"" + digest + "\"") +
            ", \"browser_download_url\": \"https://github.com/ruester/eye-care-reminder/releases/download/v1.6.0/" + assetName + "\"}]}";

        [Fact]
        public void FindsTheWindowsInstaller()
        {
            var asset = Updates.Parse(Release(), Updates.WindowsAssetName);

            Assert.Equal(new Version(1, 6, 0), asset.Version);
            Assert.Equal("eye-care-reminder-1.6.0-windows-x64.msi", asset.Name);
            Assert.Equal("https://github.com/ruester/eye-care-reminder/releases/download/v1.6.0/eye-care-reminder-1.6.0-windows-x64.msi", asset.Url);
            Assert.Equal("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", asset.Sha256);
        }

        [Fact]
        public void DigestIsOptional()
        {
            Assert.Null(Updates.Parse(Release(digest: null), Updates.WindowsAssetName).Sha256);
            Assert.Null(Updates.Parse(Release(digest: "md5:abc"), Updates.WindowsAssetName).Sha256);
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("{\"tag_name\": \"v1.6.0\"}")]
        public void InvalidResponses(string json) => Assert.Null(Updates.Parse(json, Updates.WindowsAssetName));

        [Fact]
        public void IgnoresDraftsPrereleasesBadTagsAndMissingAssets()
        {
            Assert.Null(Updates.Parse(Release(draft: true), Updates.WindowsAssetName));
            Assert.Null(Updates.Parse(Release(prerelease: true), Updates.WindowsAssetName));
            Assert.Null(Updates.Parse(Release(tag: "1.6.0"), Updates.WindowsAssetName));
            Assert.Null(Updates.Parse(Release(assetName: "other.msi"), Updates.WindowsAssetName));
        }

        [Theory]
        [InlineData("v1.6.0", "1.6.0")]
        [InlineData("v10.0.12", "10.0.12")]
        [InlineData("1.6.0", null)]
        [InlineData("v1.6", null)]
        [InlineData("v1.6.0-rc1", null)]
        [InlineData("v1.x.0", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void ParseTag(string tag, string expected) => Assert.Equal(expected, Updates.ParseTag(tag)?.ToString());

        [Theory]
        [InlineData("1.5.1.0", "1.6.0", true)]
        [InlineData("1.5.1.0", "1.5.2", true)]
        [InlineData("1.5.1.0", "1.5.1", false)]
        [InlineData("1.6.0.0", "1.5.9", false)]
        [InlineData("1.9.0.0", "1.10.0", true)]
        public void IsNewer(string current, string latest, bool expected) =>
            Assert.Equal(expected, Updates.IsNewer(Version.Parse(current), Version.Parse(latest)));

        [Fact]
        public void DevelopmentBuildsDontUpdate()
        {
            Assert.True(Updates.IsDevelopmentBuild(new Version(0, 0, 123, 0)));
            Assert.False(Updates.IsDevelopmentBuild(new Version(1, 5, 1, 0)));
            Assert.False(Updates.IsDevelopmentBuild(new Version(0, 1, 0, 0)));
        }

        [Fact]
        public void WindowsAssetName() =>
            Assert.Equal("eye-care-reminder-1.6.0-windows-x64.msi", Updates.WindowsAssetName(new Version(1, 6, 0, 0)));

        [Theory]
        [InlineData("Disabled", null)]
        [InlineData("NotChecked", "Suche nach Updates...")]
        [InlineData("Checking", "Suche nach Updates...")]
        [InlineData("UpToDate", "Ihre Version ist aktuell.")]
        [InlineData("Available", "Version 1.6.2 ist verfügbar.")]
        [InlineData("Failed", "Die Suche nach Updates ist fehlgeschlagen.")]
        [InlineData("ByAdministrator", "Updates installiert der Administrator.")]
        public void StatusText(string state, string expected)
        {
            var parsed = (UpdateState)Enum.Parse(typeof(UpdateState), state);
            Assert.Equal(expected, Updates.StatusText(parsed, new Version(1, 6, 2), Translations.German));
        }

        [Fact]
        public void CheckIsStaleWithoutOrAfterAnHour()
        {
            var now = new DateTime(2026, 12, 29, 12, 0, 0);
            var hour = TimeSpan.FromHours(1);
            Assert.True(Updates.IsStale(null, now, hour));
            Assert.False(Updates.IsStale(now.AddMinutes(-59), now, hour));
            Assert.True(Updates.IsStale(now.AddMinutes(-60), now, hour));
            Assert.True(Updates.IsStale(now.AddMinutes(5), now, hour)); // clock set back
        }
    }
}
