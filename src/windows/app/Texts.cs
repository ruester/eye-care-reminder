namespace EyeCareReminder
{
    /// <summary>
    /// All user-facing texts of the app in one language (see <see cref="Translations"/>).
    /// Placeholders: {0} in <see cref="NextBreakAt"/> and <see cref="RunningMessage"/> is a
    /// time of day; {0} in <see cref="MonitorName"/> is a number; {0}/{1} in the default hints are counts formatted with
    /// <see cref="FormatMinutes"/> / <see cref="FormatSeconds"/>. A leading "&amp;" marks the
    /// keyboard accelerator of menu items.
    /// </summary>
    internal sealed class Texts
    {
        public PluralRule PluralRule { get; set; }

        /// <summary>Counted forms "{0} minute(s)": [one, other] or [one, few, many] (see <see cref="Plural"/>).</summary>
        public string[] Minutes { get; set; }

        public string[] Seconds { get; set; }

        // Tray icon
        public string MenuSettings { get; set; }
        public string MenuBreakNow { get; set; }
        public string MenuExit { get; set; }
        /// <summary>Tray menu entry once an update is downloaded: "&amp;Update to version {0}" ({0} = "1.6.0").</summary>
        public string MenuInstallUpdate { get; set; }
        public string NextBreakAt { get; set; }

        // Settings dialog
        public string SettingsTitle { get; set; }
        public string IntervalLabel { get; set; }
        public string MinutesUnit { get; set; }
        public string IntervalDefault { get; set; }
        public string AutoHideLabel { get; set; }
        public string SecondsUnit { get; set; }
        public string AutoHideDefault { get; set; }
        public string LanguageLabel { get; set; }
        public string MonitorLabel { get; set; }
        public string PrimaryMonitor { get; set; }
        /// <summary>A monitor by its number: "Monitor {0}".</summary>
        public string MonitorName { get; set; }
        public string CornerLabel { get; set; }
        public string CornerTopLeft { get; set; }
        public string CornerTopRight { get; set; }
        public string CornerBottomLeft { get; set; }
        public string CornerBottomRight { get; set; }
        public string TestNotification { get; set; }
        public string Save { get; set; }
        public string Cancel { get; set; }

        // Notifications
        public string BreakTitle { get; set; }
        public string BreakMessage { get; set; }
        public string RunningTitle { get; set; }
        public string RunningMessage { get; set; }
        public string UpdateTitle { get; set; }
        /// <summary>Popup text of a downloaded update ({0} = "1.6.0").</summary>
        public string UpdateMessage { get; set; }

        /// <summary>Heading of the update section in the settings dialog.</summary>
        public string UpdatesLabel { get; set; }

        /// <summary>Update section: the latest release is installed.</summary>
        public string UpdateUpToDate { get; set; }

        /// <summary>Update section: a check or download is running.</summary>
        public string UpdateChecking { get; set; }

        /// <summary>Update section: "Version {0} is available." ({0} = "1.6.0").</summary>
        public string UpdateAvailable { get; set; }

        /// <summary>Update section: the last check failed (offline, GitHub unreachable).</summary>
        public string UpdateCheckFailed { get; set; }

        /// <summary>Button of the update section that installs the downloaded update.</summary>
        public string UpdateNow { get; set; }

        /// <summary>Update section on Linux root installs, which the app can't update.</summary>
        public string UpdateByAdministrator { get; set; }

        public string FormatMinutes(int count) => Plural.Format(count, PluralRule, Minutes);

        public string FormatSeconds(int count) => Plural.Format(count, PluralRule, Seconds);
    }
}
