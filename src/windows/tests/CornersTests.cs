using System.Drawing;
using System.Linq;
using Xunit;

namespace EyeCareReminder.Tests
{
    public class CornersTests
    {
        // A work area right of a 1920px primary monitor, above a 40px taskbar.
        private static readonly Rectangle Area = new Rectangle(1920, 0, 2560, 1400);
        private static readonly Size Popup = new Size(400, 100);

        [Theory]
        [InlineData("top-left", 1932, 12)]
        [InlineData("top-right", 4068, 12)]
        [InlineData("bottom-left", 1932, 1288)]
        [InlineData("bottom-right", 4068, 1288)]
        public void Position(string code, int x, int y) =>
            Assert.Equal(new Point(x, y), Corners.Position(Corners.FromSetting(code), Area, Popup, 12));

        [Theory]
        [InlineData("top-left", "top-left")]
        [InlineData("top-right", "top-right")]
        [InlineData("bottom-left", "bottom-left")]
        [InlineData("bottom-right", "bottom-right")]
        [InlineData(null, "bottom-right")]
        [InlineData("", "bottom-right")]
        [InlineData("middle", "bottom-right")]
        [InlineData("Top-Left", "bottom-right")]
        public void FromSetting(string code, string expected) => Assert.Equal(expected, Corners.Code(Corners.FromSetting(code)));

        [Fact]
        public void CodesRoundTrip()
        {
            foreach (var corner in Corners.All)
            {
                Assert.Equal(corner, Corners.FromSetting(Corners.Code(corner)));
            }
        }

        [Fact]
        public void DefaultIsBottomRight() => Assert.Equal(Corner.BottomRight, Corners.Default);

        [Fact]
        public void ListOrder() =>
            Assert.Equal(new[] { "Oben links", "Oben rechts", "Unten links", "Unten rechts" },
                Corners.All.Select(corner => Corners.Text(corner, Translations.German)));
    }
}
