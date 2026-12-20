"""Monitor choice for the reminder popup (GTK-free, unit tested).

The setting `monitor` stores a monitor's id; "" (the default) means the primary
monitor, also used when the stored one is not connected. The id comes from the
monitor's EDID (edid.py: vendor, product code and serial number, e.g.
"DEL4123-7Y2KX13"), so a monitor that is unplugged and plugged in again (into any
port) gets the reminder again. Without an EDID it is the manufacturer and model GDK
reports ("DELL U2720Q"; on X11 the vendor code and connector, "DEL DP-1"). Either
gets " #<number>" appended if it is empty or shared by several monitors.

Versions up to 1.5 stored the manufacturer-and-model id for every monitor; it still
matches (legacy_id), and migrate() replaces it with the current id.
Monitors are numbered from 1 in the order GDK lists them.
"""

from collections import namedtuple

PRIMARY = ""

# id: stored setting; number: 1-based; primary: whether it is the primary monitor;
# legacy_id: the id of versions up to 1.5.
Monitor = namedtuple("Monitor", "id number primary legacy_id")

# A drop-down entry: id to store, text to show.
Option = namedtuple("Option", "id text")


def monitors(details):
    """details: (edid_id or None, manufacturer, model, is_primary) per monitor in GDK order -> [Monitor]."""
    legacy = _numbered([" ".join(part.strip() for part in (manufacturer, model) if part and part.strip())
                        for _, manufacturer, model, _ in details])
    ids = _numbered([edid_id or legacy_id for (edid_id, _, _, _), legacy_id in zip(details, legacy)])
    return [Monitor(monitor_id, index + 1, bool(detail[3]), legacy_id)
            for index, (monitor_id, legacy_id, detail) in enumerate(zip(ids, legacy, details))]


def _numbered(names):
    """Appends " #<number>" to names that are empty or not unique."""
    return [name if name and names.count(name) == 1 else ("%s #%d" % (name, index + 1)).strip()
            for index, name in enumerate(names)]


def options(connected, texts):
    """Drop-down entries: with one monitor (or none) only the primary monitor, otherwise
    each monitor ("Monitor 1", "Monitor 2")."""
    if len(connected) <= 1:
        return [Option(PRIMARY, texts.primary_monitor)]
    return [Option(monitor.id, texts.monitor_name.format(monitor.number)) for monitor in connected]


def selected_index(connected, stored):
    """The entry to select for a stored monitor: its own, else (primary or not connected)
    the primary monitor's."""
    index = index_of(stored, connected)
    if index is None:
        index = next((i for i, monitor in enumerate(connected) if monitor.primary), 0)
    return index if len(connected) > 1 else 0


def index_of(monitor_id, connected):
    """Index of the monitor to show the popup on, or None for the primary one (also if it is
    not connected). A legacy id (versions up to 1.5) matches too."""
    if not monitor_id:
        return None
    for key in (lambda monitor: monitor.id, lambda monitor: monitor.legacy_id):
        for index, monitor in enumerate(connected):
            if key(monitor) == monitor_id:
                return index
    return None


def migrate(stored, connected):
    """The current id for a stored legacy id of a connected monitor; otherwise `stored`."""
    index = index_of(stored, connected)
    return connected[index].id if index is not None else stored
