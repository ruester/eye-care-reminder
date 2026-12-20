using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EyeCareReminder
{
    /// <summary>A connected monitor: its id (see <see cref="Monitors"/>), the screen's device name ("\\.\DISPLAY2") and whether it is the primary one.</summary>
    internal sealed class MonitorInfo
    {
        public MonitorInfo(string id, string deviceName, bool isPrimary)
        {
            Id = id;
            DeviceName = deviceName;
            IsPrimary = isPrimary;
        }

        public string Id { get; }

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

        /// <summary>The value to store: a monitor id, or <see cref="Monitors.Primary"/>.</summary>
        public string Id { get; }

        public string Text { get; }

        public override string ToString() => Text;
    }

    /// <summary>
    /// The monitor the notifications appear on. The setting stores the monitor's id from its
    /// EDID (<see cref="Edid"/>: vendor, product code and serial number, "DEL4123-7Y2KX13"), so a
    /// monitor that is unplugged and plugged in again (into any port) gets the notifications
    /// again; without an EDID the screen's device name ("\\.\DISPLAY2"). Either gets
    /// " #&lt;number&gt;" appended if several connected monitors share it. "" (the default) means
    /// the primary monitor, also used while the stored one is not connected. Versions up to 1.5
    /// stored the device name; it still matches and <see cref="Migrate"/> replaces it.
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
        /// The monitors with their ids, in the order of their device names (the numbering of the
        /// list): the EDID id, else the device name, numbered if shared.
        /// </summary>
        public static IReadOnlyList<MonitorInfo> Identify(IEnumerable<(string DeviceName, string EdidId, bool IsPrimary)> screens)
        {
            var sorted = screens.OrderBy(screen => Number(screen.DeviceName)).ThenBy(screen => screen.DeviceName).ToList();
            var ids = sorted.Select(screen => string.IsNullOrEmpty(screen.EdidId) ? screen.DeviceName : screen.EdidId).ToList();
            return sorted.Select((screen, index) => new MonitorInfo(
                ids.Count(id => id == ids[index]) > 1 ? ids[index] + " #" + (index + 1) : ids[index],
                screen.DeviceName, screen.IsPrimary)).ToList();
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
                .Select((monitor, index) => new MonitorOption(monitor.Id, string.Format(texts.MonitorName, index + 1)))
                .ToList();
        }

        /// <summary>
        /// The entry to select for a stored monitor: its own, else (primary or not connected)
        /// the primary monitor's.
        /// </summary>
        public static int SelectedIndex(IReadOnlyList<MonitorInfo> connected, string stored)
        {
            var sorted = Sorted(connected);
            var monitor = Match(sorted, stored);
            int index = monitor != null ? sorted.IndexOf(monitor) : sorted.FindIndex(m => m.IsPrimary);
            return Math.Max(0, index);
        }

        /// <summary>The connected monitor of a stored id (also a device name of versions up to 1.5), or null.</summary>
        public static MonitorInfo Match(IReadOnlyList<MonitorInfo> connected, string stored)
        {
            if (string.IsNullOrEmpty(stored))
            {
                return null;
            }
            return connected.FirstOrDefault(monitor => monitor.Id == stored)
                ?? connected.FirstOrDefault(monitor => monitor.DeviceName == stored);
        }

        /// <summary>The current id for a stored device name (versions up to 1.5) of a connected monitor; otherwise <paramref name="stored"/>.</summary>
        public static string Migrate(IReadOnlyList<MonitorInfo> connected, string stored) =>
            Match(connected, stored)?.Id ?? stored;

        public static IReadOnlyList<MonitorInfo> Connected() =>
            Identify(Screen.AllScreens.Select(screen => (screen.DeviceName, EdidId(screen.DeviceName), screen.Primary)));

        /// <summary>The screen of a stored monitor; the primary one if it is "" or not connected.</summary>
        public static Screen Find(string id)
        {
            var monitor = string.IsNullOrEmpty(id) ? null : Match(Connected(), id);
            return (monitor == null ? null : Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName == monitor.DeviceName))
                ?? Screen.PrimaryScreen;
        }

        /// <summary>
        /// The registry key below HKLM with the EDID of a monitor's device interface path
        /// ("\\?\DISPLAY#DEL4123#5&amp;1a2b3c&amp;0&amp;UID4352#{e6f07b5f-...}" ->
        /// "SYSTEM\CurrentControlSet\Enum\DISPLAY\DEL4123\5&amp;1a2b3c&amp;0&amp;UID4352\Device Parameters"), or null.
        /// </summary>
        public static string EdidKeyPath(string deviceInterfacePath)
        {
            if (string.IsNullOrEmpty(deviceInterfacePath))
            {
                return null;
            }
            string path = deviceInterfacePath.StartsWith(@"\\?\", StringComparison.Ordinal)
                ? deviceInterfacePath.Substring(4) : deviceInterfacePath;
            var parts = path.Split('#');
            if (parts.Length < 3 || parts.Take(3).Any(part => part.Length == 0 || part.Contains('\\')))
            {
                return null;
            }
            return $@"SYSTEM\CurrentControlSet\Enum\{parts[0]}\{parts[1]}\{parts[2]}\Device Parameters";
        }

        /// <summary>The EDID id of the monitor shown on a screen, or null (no EDID, or it can't be read).</summary>
        private static string EdidId(string deviceName)
        {
            try
            {
                var device = new DisplayDevice { cb = Marshal.SizeOf(typeof(DisplayDevice)) };
                for (uint index = 0; EnumDisplayDevices(deviceName, index, ref device, EDD_GET_DEVICE_INTERFACE_NAME); index++)
                {
                    if ((device.StateFlags & DISPLAY_DEVICE_ACTIVE) != 0)
                    {
                        string keyPath = EdidKeyPath(device.DeviceID);
                        if (keyPath == null)
                        {
                            return null;
                        }
                        using (var key = Registry.LocalMachine.OpenSubKey(keyPath))
                        {
                            return Edid.Identify(key?.GetValue("EDID") as byte[]);
                        }
                    }
                    device.cb = Marshal.SizeOf(typeof(DisplayDevice));
                }
            }
            catch (Exception exception) when (exception is System.Security.SecurityException
                || exception is UnauthorizedAccessException || exception is System.IO.IOException
                || exception is ExternalException)
            {
                // Fall back to the device name.
            }
            return null;
        }

        private static List<MonitorInfo> Sorted(IReadOnlyList<MonitorInfo> connected) =>
            connected.OrderBy(monitor => Number(monitor.DeviceName)).ThenBy(monitor => monitor.DeviceName).ToList();

        private const uint EDD_GET_DEVICE_INTERFACE_NAME = 0x00000001;
        private const int DISPLAY_DEVICE_ACTIVE = 0x00000001;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DisplayDevice
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDevice lpDisplayDevice, uint dwFlags);
    }
}
