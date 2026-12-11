using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EyeCareReminder
{
    /// <summary>A connected monitor: its device name ("\\.\DISPLAY2") and whether it is the primary one.</summary>
    internal sealed class MonitorInfo
    {
        public MonitorInfo(string deviceName, bool isPrimary)
        {
            DeviceName = deviceName;
            IsPrimary = isPrimary;
        }

        public string DeviceName { get; }

        public bool IsPrimary { get; }
    }

    /// <summary>An entry of the monitor list in the settings dialog.</summary>
    internal sealed class MonitorOption
    {
        public MonitorOption(string id, string text)
        {
            Id = id;
            Text = text;
        }

        /// <summary>The value to store: a device name, or <see cref="Monitors.Primary"/>.</summary>
        public string Id { get; }

        public string Text { get; }

        public override string ToString() => Text;
    }

    /// <summary>
    /// The monitor the notifications appear on. The setting stores the screen's device name
    /// ("\\.\DISPLAY2"); "" (the default) means the primary monitor, also used when the
    /// stored one is not connected.
    /// </summary>
    internal static class Monitors
    {
        public const string Primary = "";

        /// <summary>The number in the device name ("\\.\DISPLAY2" -> 2), 0 if there is none (sort order only).</summary>
        public static int Number(string deviceName)
        {
            int start = deviceName.Length;
            while (start > 0 && char.IsDigit(deviceName[start - 1]))
            {
                start--;
            }
            return start < deviceName.Length && int.TryParse(deviceName.Substring(start), out int number) ? number : 0;
        }

        /// <summary>
        /// The entries of the monitor list: with one monitor (or none) only the primary monitor,
        /// otherwise each monitor, numbered from 1 in the order of their device names
        /// ("Monitor 1", "Monitor 2").
        /// </summary>
        public static IReadOnlyList<MonitorOption> Options(IReadOnlyList<MonitorInfo> connected, Texts texts)
        {
            if (connected.Count <= 1)
            {
                return new[] { new MonitorOption(Primary, texts.PrimaryMonitor) };
            }
            return Sorted(connected)
                .Select((monitor, index) => new MonitorOption(monitor.DeviceName, string.Format(texts.MonitorName, index + 1)))
                .ToList();
        }

        /// <summary>
        /// The entry to select for a stored monitor: its own, else (primary or not connected)
        /// the primary monitor's.
        /// </summary>
        public static int SelectedIndex(IReadOnlyList<MonitorInfo> connected, string stored)
        {
            var sorted = Sorted(connected);
            int index = sorted.FindIndex(monitor => !string.IsNullOrEmpty(stored) && monitor.DeviceName == stored);
            if (index < 0)
            {
                index = sorted.FindIndex(monitor => monitor.IsPrimary);
            }
            return System.Math.Max(0, index);
        }

        public static IReadOnlyList<MonitorInfo> Connected() =>
            Screen.AllScreens.Select(screen => new MonitorInfo(screen.DeviceName, screen.Primary)).ToList();

        /// <summary>The screen of a stored monitor; the primary one if it is "" or not connected.</summary>
        public static Screen Find(string id) =>
            (string.IsNullOrEmpty(id) ? null : Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName == id))
            ?? Screen.PrimaryScreen;

        private static List<MonitorInfo> Sorted(IReadOnlyList<MonitorInfo> connected) =>
            connected.OrderBy(monitor => Number(monitor.DeviceName)).ThenBy(monitor => monitor.DeviceName).ToList();
    }
}
