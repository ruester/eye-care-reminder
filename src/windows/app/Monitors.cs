using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EyeCareReminder
{
    /// <summary>A connected monitor: its id (see <see cref="Monitors"/>), the screen's device name ("\\.\DISPLAY2") and whether it is the primary one.</summary>
    internal sealed class MonitorInfo
    {
        public MonitorInfo(string id, string deviceName, bool isPrimary, Rectangle workArea = default)
        {
            Id = id;
            DeviceName = deviceName;
            IsPrimary = isPrimary;
            WorkArea = workArea;
        }

        /// <summary>The desktop area without the taskbar (empty in tests).</summary>
        public Rectangle WorkArea { get; }

        public override string ToString() => $"{Id} = {DeviceName}{(IsPrimary ? " (primary)" : "")} {WorkArea}";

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
    /// again; if its EDID can't be read, the hardware id of its device path ("DEL4123"); without
    /// either the screen's device name ("\\.\DISPLAY2"). Either gets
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
        public static IReadOnlyList<MonitorInfo> Identify(IEnumerable<(string DeviceName, string EdidId, bool IsPrimary)> screens) =>
            Identify(screens.Select(screen => (screen.DeviceName, screen.EdidId, screen.IsPrimary, Rectangle.Empty)));

        public static IReadOnlyList<MonitorInfo> Identify(
            IEnumerable<(string DeviceName, string EdidId, bool IsPrimary, Rectangle WorkArea)> screens)
        {
            var sorted = screens.OrderBy(screen => Number(screen.DeviceName)).ThenBy(screen => screen.DeviceName).ToList();
            var ids = sorted.Select(screen => string.IsNullOrEmpty(screen.EdidId) ? screen.DeviceName : screen.EdidId).ToList();
            return sorted.Select((screen, index) => new MonitorInfo(
                ids.Count(id => id == ids[index]) > 1 ? ids[index] + " #" + (index + 1) : ids[index],
                screen.DeviceName, screen.IsPrimary, screen.WorkArea)).ToList();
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

        /// <summary>
        /// The connected monitor of a stored id, or null. In this order: the same id; the same
        /// device name (the id of versions up to 1.5); the only monitor with the same id without
        /// " #&lt;number&gt;" (identical monitors are numbered in device-name order, which changes
        /// when one is unplugged); the only monitor of the same model ("DEL4123") if one of the
        /// two ids has no serial number (the EDID couldn't be read once, e.g. just after plugging
        /// the monitor in, and the hardware id stood in for it).
        /// </summary>
        public static MonitorInfo Match(IReadOnlyList<MonitorInfo> connected, string stored)
        {
            if (string.IsNullOrEmpty(stored))
            {
                return null;
            }
            string model = Model(stored);
            return connected.FirstOrDefault(monitor => monitor.Id == stored)
                ?? connected.FirstOrDefault(monitor => monitor.DeviceName == stored)
                ?? Only(connected.Where(monitor => Unnumbered(monitor.Id) == Unnumbered(stored)))
                ?? (model == null ? null : Only(connected.Where(monitor => Model(monitor.Id) == model
                    && (!HasSerial(stored) || !HasSerial(monitor.Id)))));
        }

        /// <summary>
        /// The id to store for a stored one: the matched monitor's id if it identifies the monitor
        /// better (a device name of versions up to 1.5, or an id without serial number when the
        /// EDID has one); otherwise <paramref name="stored"/>, never an id with less information.
        /// </summary>
        public static string Migrate(IReadOnlyList<MonitorInfo> connected, string stored)
        {
            var monitor = Match(connected, stored);
            if (monitor == null || monitor.Id == stored)
            {
                return stored;
            }
            bool better = monitor.DeviceName == stored
                || (Model(stored) != null && !HasSerial(stored) && HasSerial(monitor.Id));
            return better ? monitor.Id : stored;
        }

        /// <summary>
        /// The monitor to store when the settings dialog is saved: the stored one while its
        /// preselected entry is unchanged (it may not be connected right now, or matched another
        /// id of the same monitor), else the selected entry's id. With several monitors that is
        /// a monitor's id even if it is the primary one, because the primary monitor can change
        /// (Windows may make another one primary while the chosen one is unplugged).
        /// </summary>
        public static string ToStore(string stored, string selectedId, bool selectionUnchanged) =>
            selectionUnchanged && !string.IsNullOrEmpty(stored) ? stored : selectedId ?? Primary;

        /// <summary>An id without its " #&lt;number&gt;" suffix.</summary>
        public static string Unnumbered(string id)
        {
            int hash = id.LastIndexOf(" #", StringComparison.Ordinal);
            return hash > 0 && id.Substring(hash + 2).All(char.IsDigit) && hash + 2 < id.Length ? id.Substring(0, hash) : id;
        }

        /// <summary>The model ("DEL4123") of an EDID or hardware id ("DEL4123-7Y2KX13 #2"), null for other ids (device names).</summary>
        public static string Model(string id)
        {
            string unnumbered = Unnumbered(id);
            string model = unnumbered.Split('-')[0];
            bool edidShaped = model.Length == 7 && model.Take(3).All(c => c >= 'A' && c <= 'Z')
                && model.Skip(3).All(Uri.IsHexDigit);
            return edidShaped ? model : null;
        }

        private static bool HasSerial(string id) => Model(id) != null && Unnumbered(id).Length > 7;

        private static MonitorInfo Only(IEnumerable<MonitorInfo> monitors)
        {
            var list = monitors.Take(2).ToList();
            return list.Count == 1 ? list[0] : null;
        }

        /// <summary>
        /// The connected monitors, asked from Windows each time (Screen.AllScreens is cached until
        /// a display change event, which may come late or not at all).
        /// </summary>
        public static IReadOnlyList<MonitorInfo> Connected()
        {
            var screens = new List<(string, string, bool, Rectangle)>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (handle, hdc, rect, data) =>
            {
                var info = new MonitorInfoEx { cbSize = Marshal.SizeOf(typeof(MonitorInfoEx)) };
                if (GetMonitorInfo(handle, ref info))
                {
                    var work = info.rcWork;
                    screens.Add((info.szDevice, EdidId(info.szDevice), (info.dwFlags & MONITORINFOF_PRIMARY) != 0,
                        Rectangle.FromLTRB(work.Left, work.Top, work.Right, work.Bottom)));
                }
                return true;
            }, IntPtr.Zero);
            if (screens.Count == 0)
            {
                screens.AddRange(Screen.AllScreens.Select(screen =>
                    (screen.DeviceName, EdidId(screen.DeviceName), screen.Primary, screen.WorkingArea)));
            }
            return Identify(screens);
        }

        /// <summary>The work area of a stored monitor; the primary one's if it is "" or not connected (logged).</summary>
        public static Rectangle WorkArea(string id)
        {
            var connected = Connected();
            var monitor = Match(connected, id);
            var shown = monitor ?? connected.FirstOrDefault(m => m.IsPrimary) ?? connected.FirstOrDefault();
            Log.Write($"Popup for monitor \"{id}\" ({(monitor != null ? "connected" : "primary")}) on {shown?.DeviceName}; " +
                $"connected: {string.Join("; ", connected)}");
            return shown?.WorkArea ?? Screen.PrimaryScreen.WorkingArea;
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

        /// <summary>
        /// The hardware id in a monitor's device interface path ("\\?\DISPLAY#DEL4123#..." ->
        /// "DEL4123"), or null; "Default_Monitor" (no EDID) doesn't identify a monitor.
        /// </summary>
        public static string HardwareId(string deviceInterfacePath)
        {
            string keyPath = EdidKeyPath(deviceInterfacePath);
            if (keyPath == null)
            {
                return null;
            }
            string id = keyPath.Split('\\')[4];
            return id.Equals("Default_Monitor", StringComparison.OrdinalIgnoreCase) ? null : id;
        }

        /// <summary>
        /// The id of the monitor shown on a screen: from its EDID, else the hardware id of its device
        /// path; null if neither is available (logged).
        /// </summary>
        private static string EdidId(string deviceName)
        {
            string path = null;
            try
            {
                path = MonitorDevicePath(deviceName);
                string keyPath = EdidKeyPath(path);
                if (keyPath != null)
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(keyPath))
                    {
                        string id = Edid.Identify(key?.GetValue("EDID") as byte[]);
                        if (id != null)
                        {
                            return id;
                        }
                    }
                }
            }
            catch (Exception exception) when (exception is System.Security.SecurityException
                || exception is UnauthorizedAccessException || exception is System.IO.IOException
                || exception is ExternalException)
            {
                Log.Write($"EDID of {deviceName} ({path}): {exception.Message}");
            }
            string hardwareId = HardwareId(path);
            Log.Write($"No EDID for {deviceName} (device path \"{path}\"): using {hardwareId ?? "the device name"}");
            return hardwareId;
        }

        /// <summary>The device interface path of the monitor on a screen: the first active one, else the first one; null if there is none.</summary>
        private static string MonitorDevicePath(string deviceName)
        {
            string first = null;
            var device = new DisplayDevice { cb = Marshal.SizeOf(typeof(DisplayDevice)) };
            for (uint index = 0; EnumDisplayDevices(deviceName, index, ref device, EDD_GET_DEVICE_INTERFACE_NAME); index++)
            {
                if (!string.IsNullOrEmpty(device.DeviceID))
                {
                    if ((device.StateFlags & DISPLAY_DEVICE_ACTIVE) != 0)
                    {
                        return device.DeviceID;
                    }
                    first = first ?? device.DeviceID;
                }
                device = new DisplayDevice { cb = Marshal.SizeOf(typeof(DisplayDevice)) };
            }
            return first;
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

        private const int MONITORINFOF_PRIMARY = 0x00000001;

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MonitorInfoEx
        {
            public int cbSize;
            public Rect rcMonitor;
            public Rect rcWork;
            public int dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr data);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoEx info);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDevice lpDisplayDevice, uint dwFlags);
    }
}
