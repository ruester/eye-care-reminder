"""The corner of the work area the reminder popup appears in (GTK-free, unit tested).

The setting `corner` stores one of the codes below, as the Windows app does
(`Corners.cs`); a missing or unknown value means bottom right.
"""

TOP_LEFT = "top-left"
TOP_RIGHT = "top-right"
BOTTOM_LEFT = "bottom-left"
BOTTOM_RIGHT = "bottom-right"

DEFAULT = BOTTOM_RIGHT

# The order of the settings dialog's list.
ALL = (TOP_LEFT, TOP_RIGHT, BOTTOM_LEFT, BOTTOM_RIGHT)


def from_setting(code):
    """The corner of a stored code; DEFAULT if it is missing or unknown."""
    return code if code in ALL else DEFAULT


def text(corner, texts):
    return {
        TOP_LEFT: texts.corner_top_left,
        TOP_RIGHT: texts.corner_top_right,
        BOTTOM_LEFT: texts.corner_bottom_left,
    }.get(corner, texts.corner_bottom_right)


def position(corner, area, size, margin):
    """(x, y) of a window of size (width, height) in a corner of area (x, y, width, height),
    margin away from its edges."""
    x, y, width, height = area
    left = corner in (TOP_LEFT, BOTTOM_LEFT)
    top = corner in (TOP_LEFT, TOP_RIGHT)
    return (x + margin if left else x + width - size[0] - margin,
            y + margin if top else y + height - size[1] - margin)
