using Microsoft.Win32;

namespace EyeCareReminder
{
    /// <summary>Per-user settings stored in HKCU\Software\EyeCareReminder.</summary>
    internal static class Settings
    {
        public const int DefaultIntervalMinutes = 20;
        public const int MinIntervalMinutes = 1;
        public const int MaxIntervalMinutes = 24 * 60;

        public const bool DefaultAutoHide = true;
        public const int DefaultAutoHideSeconds = 60;
        public const int MinAutoHideSeconds = 1;
        public const int MaxAutoHideSeconds = 5 * 60;

        /// <summary>Registry key below HKCU; tests point it to a separate key.</summary>
        internal static string KeyPath { get; set; } = @"Software\EyeCareReminder";
        private const string IntervalValueName = "IntervalMinutes";
        private const string AutoHideValueName = "AutoHide";
        private const string AutoHideSecondsValueName = "AutoHideSeconds";

        /// <summary>Language code (REG_SZ, see <see cref="Languages"/>); also written by the installer.</summary>
        private const string LanguageValueName = "Language";

        /// <summary>Monitor of the notifications (REG_SZ, see <see cref="Monitors"/>); missing or "" = primary.</summary>
        private const string MonitorValueName = "Monitor";

        /// <summary>Corner of the notifications (REG_SZ, see <see cref="Corners"/>); missing or unknown = bottom right.</summary>
        private const string CornerValueName = "Corner";

        public static bool Exists()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                return key?.GetValue(IntervalValueName) != null;
            }
        }

        public static int LoadIntervalMinutes() =>
            LoadDword(IntervalValueName, MinIntervalMinutes, MaxIntervalMinutes, DefaultIntervalMinutes);

        public static void SaveIntervalMinutes(int minutes) => SaveDword(IntervalValueName, minutes);

        public static bool LoadAutoHide() => LoadDword(AutoHideValueName, 0, 1, DefaultAutoHide ? 1 : 0) == 1;

        public static int LoadAutoHideSeconds() =>
            LoadDword(AutoHideSecondsValueName, MinAutoHideSeconds, MaxAutoHideSeconds, DefaultAutoHideSeconds);

        public static void SaveAutoHide(bool enabled, int seconds)
        {
            SaveDword(AutoHideValueName, enabled ? 1 : 0);
            SaveDword(AutoHideSecondsValueName, seconds);
        }

        /// <summary>The stored language code, or null (not validated, see <see cref="Languages.FromSetting(string)"/>).</summary>
        public static string LoadLanguage() => LoadString(LanguageValueName);

        public static void SaveLanguage(string code) => SaveString(LanguageValueName, code);

        /// <summary>The stored monitor id (see <see cref="Monitors"/>), or "" for the primary monitor.</summary>
        public static string LoadMonitor() => LoadString(MonitorValueName) ?? Monitors.Primary;

        public static void SaveMonitor(string id) => SaveString(MonitorValueName, id ?? Monitors.Primary);

        public static Corner LoadCorner() => Corners.FromSetting(LoadString(CornerValueName));

        public static void SaveCorner(Corner corner) => SaveString(CornerValueName, Corners.Code(corner));

        private static string LoadString(string name)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                return key?.GetValue(name) as string;
            }
        }

        private static void SaveString(string name, string value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                key.SetValue(name, value, RegistryValueKind.String);
            }
        }

        private static int LoadDword(string name, int min, int max, int defaultValue)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                if (key?.GetValue(name) is int value && value >= min && value <= max)
                {
                    return value;
                }
            }
            return defaultValue;
        }

        private static void SaveDword(string name, int value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                key.SetValue(name, value, RegistryValueKind.DWord);
            }
        }
    }
}
