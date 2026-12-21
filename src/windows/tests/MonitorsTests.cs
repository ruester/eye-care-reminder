using System.Linq;
using Xunit;

namespace EyeCareReminder.Tests
{
    public class MonitorsTests
    {
        private static readonly Texts German = Translations.German;

        // Without EDID: the device name is the id (as in versions up to 1.5).
        private static readonly MonitorInfo Display1 = new MonitorInfo(@"\\.\DISPLAY1", @"\\.\DISPLAY1", false);
        private static readonly MonitorInfo Display2 = new MonitorInfo(@"\\.\DISPLAY2", @"\\.\DISPLAY2", true);
        private static readonly MonitorInfo Display10 = new MonitorInfo(@"\\.\DISPLAY10", @"\\.\DISPLAY10", false);

        [Theory]
        [InlineData(@"\\.\DISPLAY1", 1)]
        [InlineData(@"\\.\DISPLAY12", 12)]
        [InlineData("DISPLAY", 0)]
        [InlineData("", 0)]
        public void Number(string deviceName, int expected)
        {
            Assert.Equal(expected, Monitors.Number(deviceName));
        }

        [Fact]
        public void OneMonitorOffersOnlyThePrimaryMonitor()
        {
            var options = Monitors.Options(new[] { Display1 }, German);

            Assert.Equal(new[] { (Monitors.Primary, "Hauptbildschirm") }, options.Select(o => (o.Id, o.Text)));
            Assert.Single(Monitors.Options(new MonitorInfo[0], German));
        }

        [Fact]
        public void SeveralMonitorsAreNumberedFromOneInDeviceOrder()
        {
            var options = Monitors.Options(new[] { Display10, Display2, Display1 }, German);

            Assert.Equal(new[]
            {
                (@"\\.\DISPLAY1", "Bildschirm 1"),
                (@"\\.\DISPLAY2", "Bildschirm 2"),
                (@"\\.\DISPLAY10", "Bildschirm 3"),
            }, options.Select(o => (o.Id, o.Text)));
            Assert.Equal("Monitor 2", Monitors.Options(new[] { Display1, Display2 }, Translations.English)[1].Text);
        }

        [Theory]
        [InlineData(@"\\.\DISPLAY10", 2)]
        [InlineData(@"\\.\DISPLAY1", 0)]
        [InlineData("", 1)] // primary: DISPLAY2
        [InlineData(@"\\.\DISPLAY3", 1)] // not connected: primary
        public void SelectedIndex(string stored, int expected)
        {
            Assert.Equal(expected, Monitors.SelectedIndex(new[] { Display10, Display2, Display1 }, stored));
        }

        [Fact]
        public void IdsComeFromTheEdidElseTheDeviceNameAndAreNumberedIfShared()
        {
            var monitors = Monitors.Identify(new[]
            {
                (@"\\.\DISPLAY3", "AOC2402", false),
                (@"\\.\DISPLAY1", "DEL4123-7Y2KX13", true),
                (@"\\.\DISPLAY2", "AOC2402", false),
                (@"\\.\DISPLAY4", (string)null, false),
            });

            Assert.Equal(new[] { "DEL4123-7Y2KX13", "AOC2402 #2", "AOC2402 #3", @"\\.\DISPLAY4" }, monitors.Select(m => m.Id));
            Assert.Equal(new[] { @"\\.\DISPLAY1", @"\\.\DISPLAY2", @"\\.\DISPLAY3", @"\\.\DISPLAY4" }, monitors.Select(m => m.DeviceName));
            Assert.True(monitors[0].IsPrimary);
        }

        [Fact]
        public void RepluggedMonitorIsFoundAgainUnderAnotherDeviceName()
        {
            var before = Monitors.Identify(new[] { (@"\\.\DISPLAY1", "LGD0611", true), (@"\\.\DISPLAY2", "DEL4123-7Y2KX13", false) });
            string stored = before[1].Id;

            var unplugged = Monitors.Identify(new[] { (@"\\.\DISPLAY1", "LGD0611", true) });
            Assert.Null(Monitors.Match(unplugged, stored));
            Assert.Equal(0, Monitors.SelectedIndex(unplugged, stored));

            var replugged = Monitors.Identify(new[]
            {
                (@"\\.\DISPLAY1", "LGD0611", true),
                (@"\\.\DISPLAY2", "AOC2402", false),
                (@"\\.\DISPLAY3", "DEL4123-7Y2KX13", false),
            });
            Assert.Equal(@"\\.\DISPLAY3", Monitors.Match(replugged, stored).DeviceName);
            Assert.Equal(2, Monitors.SelectedIndex(replugged, stored));
        }

        [Fact]
        public void DeviceNamesOfOlderVersionsStillMatchAndMigrate()
        {
            var connected = Monitors.Identify(new[] { (@"\\.\DISPLAY1", "LGD0611", true), (@"\\.\DISPLAY2", "DEL4123-7Y2KX13", false) });

            Assert.Equal(1, Monitors.SelectedIndex(connected, @"\\.\DISPLAY2"));
            Assert.Equal("DEL4123-7Y2KX13", Monitors.Migrate(connected, @"\\.\DISPLAY2"));
            Assert.Equal("DEL4123-7Y2KX13", Monitors.Migrate(connected, "DEL4123-7Y2KX13"));
            Assert.Equal(@"\\.\DISPLAY5", Monitors.Migrate(connected, @"\\.\DISPLAY5")); // not connected: kept
            Assert.Equal(Monitors.Primary, Monitors.Migrate(connected, Monitors.Primary));
        }

        [Theory]
        [InlineData(@"\\?\DISPLAY#DEL4123#5&1a2b3c&0&UID4352#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}",
            @"SYSTEM\CurrentControlSet\Enum\DISPLAY\DEL4123\5&1a2b3c&0&UID4352\Device Parameters")]
        [InlineData(@"DISPLAY#GSM5B7F#4&abc&0&UID256#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}",
            @"SYSTEM\CurrentControlSet\Enum\DISPLAY\GSM5B7F\4&abc&0&UID256\Device Parameters")]
        [InlineData("", null)]
        [InlineData(null, null)]
        [InlineData(@"\\?\DISPLAY#DEL4123", null)]
        [InlineData(@"\\?\DISPLAY#..\SAM#x#{guid}", null)]
        public void EdidKeyPath(string deviceInterfacePath, string expected)
        {
            Assert.Equal(expected, Monitors.EdidKeyPath(deviceInterfacePath));
        }

        [Theory]
        [InlineData(@"\\?\DISPLAY#DEL4123#5&1a2b3c&0&UID4352#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}", "DEL4123")]
        [InlineData(@"\\?\DISPLAY#Default_Monitor#4&abc&0&UID0#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void HardwareId(string deviceInterfacePath, string expected)
        {
            Assert.Equal(expected, Monitors.HardwareId(deviceInterfacePath));
        }

        [Fact]
        public void ConnectedMonitorsHaveOneOrNoPrimaryAndDistinctIds()
        {
            // Runs the real screen and EDID lookup (CI: the runner's virtual display).
            var connected = Monitors.Connected();

            Assert.NotEmpty(connected);
            Assert.True(connected.Count(m => m.IsPrimary) <= 1);
            Assert.Equal(connected.Count, connected.Select(m => m.Id).Distinct().Count());
            Assert.All(connected, m => Assert.False(string.IsNullOrEmpty(m.Id)));
            Assert.All(connected, m => Assert.False(m.WorkArea.IsEmpty));
            Assert.Contains(connected, m => m.WorkArea == Monitors.WorkArea(Monitors.Primary));
        }

        [Fact]
        public void SelectedIndexWithOneMonitorIsTheOnlyEntry()
        {
            Assert.Equal(0, Monitors.SelectedIndex(new[] { Display1 }, @"\\.\DISPLAY3"));
            Assert.Equal(0, Monitors.SelectedIndex(new MonitorInfo[0], Monitors.Primary));
        }
    }
}
