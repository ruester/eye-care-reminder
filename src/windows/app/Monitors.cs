using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EyeCareReminder
{
    /// <summary>A connected monitor: its device name ("\\.\DISPLAY2") and size in pixels.</summary>
    internal sealed class MonitorInfo
    {
        public MonitorInfo(string deviceName, Size size)
        {
            DeviceName = deviceName;
            Size = size;
        }

        public string DeviceName { get; }

        public Size Size { get; }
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

        /// <summary>The number Windows gives the monitor ("\\.\DISPLAY2" -> 2), 0 if there is none.</summary>
        public static int Number(string deviceName)
        {
            int start = deviceName.Length;
            while (start > 0 && char.IsDigit(deviceName[start - 1]))
            {
                start--;
            }
            return start < deviceName.Length && int.TryParse(deviceName.Substring(start), out int number) ? number : 0;
        }

        /// <summary>"Monitor 2", or the device name if it has no number.</summary>
        public static string Name(string deviceName, Texts texts)
        {
            int number = Number(deviceName);
            return number > 0 ? string.Format(texts.MonitorName, number) : deviceName;
        }

        /// <summary>"Monitor 2 (2560 × 1440)"</summary>
        public static string Label(MonitorInfo monitor, Texts texts) =>
            $"{Name(monitor.DeviceName, texts)} ({monitor.Size.Width} × {monitor.Size.Height})";

        /// <summary>
        /// The entries of the monitor list: the primary monitor (default), and with more than
        /// one monitor each of them by number, plus the selected one if it is not connected.
        /// </summary>
        public static IReadOnlyList<MonitorOption> Options(IReadOnlyList<MonitorInfo> connected, string selected, Texts texts)
        {
            var options = new List<MonitorOption> { new MonitorOption(Primary, texts.PrimaryMonitor) };
            if (connected.Count <= 1)
            {
                return options;
            }
            options.AddRange(connected
                .OrderBy(monitor => Number(monitor.DeviceName))
                .Select(monitor => new MonitorOption(monitor.DeviceName, Label(monitor, texts))));
            if (!string.IsNullOrEmpty(selected) && connected.All(monitor => monitor.DeviceName != selected))
            {
                options.Add(new MonitorOption(selected, string.Format(texts.MonitorNotConnected, Name(selected, texts))));
            }
            return options;
        }

        public static IReadOnlyList<MonitorInfo> Connected() =>
            Screen.AllScreens.Select(screen => new MonitorInfo(screen.DeviceName, screen.Bounds.Size)).ToList();

        /// <summary>The screen of a stored monitor; the primary one if it is "" or not connected.</summary>
        public static Screen Find(string id) =>
            (string.IsNullOrEmpty(id) ? null : Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName == id))
            ?? Screen.PrimaryScreen;
    }
}
