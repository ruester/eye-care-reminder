using System;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace EyeCareReminder
{
    /// <summary>The installer of a published release (see <see cref="Updates.Parse"/>).</summary>
    internal sealed class ReleaseAsset
    {
        public ReleaseAsset(Version version, string name, string url, string sha256)
        {
            Version = version;
            Name = name;
            Url = url;
            Sha256 = sha256;
        }

        public Version Version { get; }

        /// <summary>File name ("eye-care-reminder-1.6.0-windows-x64.msi").</summary>
        public string Name { get; }

        public string Url { get; }

        /// <summary>Lowercase hex SHA-256 from GitHub's asset digest, or null if GitHub gave none.</summary>
        public string Sha256 { get; }
    }

    /// <summary>
    /// Release lookup for the updater (UI-free, unit tested; same rules as the Linux app's
    /// updates.py): the latest GitHub release of the repository, its version from the tag
    /// ("v1.6.0") and the installer asset of this platform.
    /// </summary>
    /// <summary>What the update section of the settings dialog shows.</summary>
    internal enum UpdateState
    {
        /// <summary>Development build (0.0.x) or an install the app can't update: no updates.</summary>
        Disabled,
        /// <summary>Linux root install: updated by the administrator.</summary>
        ByAdministrator,
        NotChecked,
        Checking,
        UpToDate,
        /// <summary>A newer release is downloaded and verified.</summary>
        Available,
        Failed,
    }

    internal static class Updates
    {
        /// <summary>
        /// The text of the update section; null if the section is hidden. <paramref name="available"/>
        /// is the downloaded version (state <see cref="UpdateState.Available"/>).
        /// </summary>
        public static string StatusText(UpdateState state, Version available, Texts texts)
        {
            switch (state)
            {
                case UpdateState.ByAdministrator:
                    return texts.UpdateByAdministrator;
                case UpdateState.NotChecked:
                case UpdateState.Checking:
                    return texts.UpdateChecking;
                case UpdateState.UpToDate:
                    return texts.UpdateUpToDate;
                case UpdateState.Available:
                    return string.Format(texts.UpdateAvailable, AppVersion.Display(available).Substring(1));
                case UpdateState.Failed:
                    return texts.UpdateCheckFailed;
                default:
                    return null;
            }
        }

        /// <summary>Whether opening the settings should check now: never checked, or the last check is older than <paramref name="maxAge"/>.</summary>
        public static bool IsStale(DateTime? lastCheck, DateTime now, TimeSpan maxAge) =>
            lastCheck == null || now - lastCheck.Value >= maxAge || now < lastCheck.Value;

        public const string LatestReleaseUrl = "https://api.github.com/repos/ruester/eye-care-reminder/releases/latest";

        public static string WindowsAssetName(Version version) =>
            $"eye-care-reminder-{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}-windows-x64.msi";

        /// <summary>"v1.6.0" -> 1.6.0; null unless it is "v" + major.minor.patch.</summary>
        public static Version ParseTag(string tag)
        {
            if (tag == null || !tag.StartsWith("v", StringComparison.Ordinal))
            {
                return null;
            }
            var parts = tag.Substring(1).Split('.');
            if (parts.Length != 3)
            {
                return null;
            }
            var numbers = new int[3];
            for (int i = 0; i < 3; i++)
            {
                if (parts[i].Length == 0 || parts[i].Length > 9 || !IsDigits(parts[i]))
                {
                    return null;
                }
                numbers[i] = int.Parse(parts[i]);
            }
            return new Version(numbers[0], numbers[1], numbers[2]);
        }

        /// <summary>Whether <paramref name="latest"/> is newer than <paramref name="current"/> (major.minor.patch).</summary>
        public static bool IsNewer(Version current, Version latest) =>
            latest != null && Normalize(latest).CompareTo(Normalize(current)) > 0;

        /// <summary>CI and local builds are 0.0.x: they never update themselves.</summary>
        public static bool IsDevelopmentBuild(Version current) => current.Major == 0 && current.Minor == 0;

        /// <summary>
        /// The installer of the release in a GitHub "latest release" response, or null (no
        /// valid tag, a draft or prerelease, or no asset named <paramref name="assetName"/>(version)).
        /// </summary>
        public static ReleaseAsset Parse(string json, Func<Version, string> assetName)
        {
            object parsed;
            try
            {
                parsed = new JavaScriptSerializer().DeserializeObject(json);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
            {
                return null;
            }
            if (!(parsed is IDictionary<string, object> release)
                || Get(release, "draft") is true || Get(release, "prerelease") is true)
            {
                return null;
            }
            var version = ParseTag(Get(release, "tag_name") as string);
            if (version == null || !(Get(release, "assets") is IEnumerable assets))
            {
                return null;
            }
            string name = assetName(version);
            foreach (var item in assets)
            {
                if (item is IDictionary<string, object> asset && Get(asset, "name") as string == name
                    && Get(asset, "browser_download_url") is string url
                    && url.StartsWith("https://", StringComparison.Ordinal))
                {
                    return new ReleaseAsset(version, name, url, Sha256(Get(asset, "digest") as string));
                }
            }
            return null;
        }

        /// <summary>"sha256:ABC..." -> "abc..."; null for anything else.</summary>
        private static string Sha256(string digest)
        {
            const string prefix = "sha256:";
            if (digest == null || !digest.StartsWith(prefix, StringComparison.Ordinal))
            {
                return null;
            }
            string hex = digest.Substring(prefix.Length).ToLowerInvariant();
            if (hex.Length != 64)
            {
                return null;
            }
            foreach (char c in hex)
            {
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                {
                    return null;
                }
            }
            return hex;
        }

        private static object Get(IDictionary<string, object> dictionary, string key) =>
            dictionary.TryGetValue(key, out object value) ? value : null;

        private static Version Normalize(Version version) =>
            new Version(version.Major, version.Minor, Math.Max(0, version.Build));

        private static bool IsDigits(string text)
        {
            foreach (char c in text)
            {
                if (c < '0' || c > '9')
                {
                    return false;
                }
            }
            return true;
        }
    }
}
