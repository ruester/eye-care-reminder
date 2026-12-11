using System.Linq;
using Xunit;

namespace EyeCareReminder.Tests
{
    public class MonitorsTests
    {
        private static readonly Texts German = Translations.German;

        private static readonly MonitorInfo Display1 = new MonitorInfo(@"\\.\DISPLAY1", false);
        private static readonly MonitorInfo Display2 = new MonitorInfo(@"\\.\DISPLAY2", true);
        private static readonly MonitorInfo Display10 = new MonitorInfo(@"\\.\DISPLAY10", false);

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
        public void SelectedIndexWithOneMonitorIsTheOnlyEntry()
        {
            Assert.Equal(0, Monitors.SelectedIndex(new[] { Display1 }, @"\\.\DISPLAY3"));
            Assert.Equal(0, Monitors.SelectedIndex(new MonitorInfo[0], Monitors.Primary));
        }
    }
}
