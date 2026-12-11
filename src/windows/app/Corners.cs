using System.Collections.Generic;
using System.Drawing;

namespace EyeCareReminder
{
    /// <summary>The corner of the work area the notifications appear in.</summary>
    internal enum Corner
    {
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
    }

    /// <summary>
    /// The notification corner: stored as "top-left", "top-right", "bottom-left" or
    /// "bottom-right" (the same codes as the Linux app); missing or unknown = bottom right.
    /// </summary>
    internal static class Corners
    {
        public const Corner Default = Corner.BottomRight;

        /// <summary>The order of the settings dialog's list.</summary>
        public static readonly IReadOnlyList<Corner> All =
            new[] { Corner.TopLeft, Corner.TopRight, Corner.BottomLeft, Corner.BottomRight };

        public static string Code(Corner corner)
        {
            switch (corner)
            {
                case Corner.TopLeft: return "top-left";
                case Corner.TopRight: return "top-right";
                case Corner.BottomLeft: return "bottom-left";
                default: return "bottom-right";
            }
        }

        /// <summary>The corner of a stored code; <see cref="Default"/> if it is missing or unknown.</summary>
        public static Corner FromSetting(string code)
        {
            foreach (var corner in All)
            {
                if (Code(corner) == code)
                {
                    return corner;
                }
            }
            return Default;
        }

        public static string Text(Corner corner, Texts texts)
        {
            switch (corner)
            {
                case Corner.TopLeft: return texts.CornerTopLeft;
                case Corner.TopRight: return texts.CornerTopRight;
                case Corner.BottomLeft: return texts.CornerBottomLeft;
                default: return texts.CornerBottomRight;
            }
        }

        /// <summary>The location of a window of the given size in a corner of the work area, <paramref name="margin"/> away from its edges.</summary>
        public static Point Position(Corner corner, Rectangle area, Size size, int margin)
        {
            bool left = corner == Corner.TopLeft || corner == Corner.BottomLeft;
            bool top = corner == Corner.TopLeft || corner == Corner.TopRight;
            return new Point(
                left ? area.Left + margin : area.Right - size.Width - margin,
                top ? area.Top + margin : area.Bottom - size.Height - margin);
        }
    }
}
