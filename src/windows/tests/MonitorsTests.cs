using System.Drawing;
using System.Linq;
using Xunit;

namespace EyeCareReminder.Tests
{
    public class MonitorsTests
    {
        private static readonly Texts English = Translations.English;

        private static readonly MonitorInfo Display1 = new MonitorInfo(@"\\.\DISPLAY1", new Size(2560, 1440));
        private static readonly MonitorInfo Display2 = new MonitorInfo(@"\\.\DISPLAY2", new Size(1920, 1080));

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
        public void Labels()
        {
            Assert.Equal("Monitor 2 (1920 × 1080)", Monitors.Label(Display2, English));
            Assert.Equal("Bildschirm 2 (1920 × 1080)", Monitors.Label(Display2, Translations.German));
            Assert.Equal("Virtual (1 × 1)", Monitors.Label(new MonitorInfo("Virtual", new Size(1, 1)), English));
        }

        [Fact]
        public void OneMonitorOffersOnlyThePrimaryMonitor()
        {
            var options = Monitors.Options(new[] { Display1 }, Monitors.Primary, English);

            Assert.Equal(new[] { (Monitors.Primary, "Primary monitor") }, options.Select(o => (o.Id, o.Text)));
            // A stored monitor that is missing doesn't add an entry either.
            Assert.Single(Monitors.Options(new[] { Display1 }, @"\\.\DISPLAY3", English));
            Assert.Single(Monitors.Options(new MonitorInfo[0], Monitors.Primary, English));
        }

        [Fact]
        public void SeveralMonitorsAreListedByNumber()
        {
            var options = Monitors.Options(new[] { Display2, Display1 }, Display2.DeviceName, English);

            Assert.Equal(new[]
            {
                (Monitors.Primary, "Primary monitor"),
                (@"\\.\DISPLAY1", "Monitor 1 (2560 × 1440)"),
                (@"\\.\DISPLAY2", "Monitor 2 (1920 × 1080)"),
            }, options.Select(o => (o.Id, o.Text)));
        }

        [Fact]
        public void MissingStoredMonitorIsKeptAsAnEntry()
        {
            var options = Monitors.Options(new[] { Display1, Display2 }, @"\\.\DISPLAY3", English);

            Assert.Equal((@"\\.\DISPLAY3", "Monitor 3 (not connected)"), (options.Last().Id, options.Last().Text));
            Assert.Equal(4, options.Count);
        }
    }
}
