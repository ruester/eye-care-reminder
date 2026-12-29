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

import re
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
    not connected). In this order (as Monitors.Match on Windows): the same id; the same
    legacy id (versions up to 1.5); the only monitor with the same id without " #<number>"
    (shared ids are numbered in GDK order, which changes when one is unplugged); the only
    monitor of the same model ("DEL4123") if one of the two ids has no serial number."""
    if not monitor_id:
        return None
    model_of = model(monitor_id)
    tests = (
        lambda monitor: monitor.id == monitor_id,
        lambda monitor: monitor.legacy_id == monitor_id,
        lambda monitor: unnumbered(monitor.id) == unnumbered(monitor_id),
        lambda monitor: model_of is not None and model(monitor.id) == model_of
        and not (has_serial(monitor_id) and has_serial(monitor.id)),
    )
    for position, test in enumerate(tests):
        found = [index for index, monitor in enumerate(connected) if test(monitor)]
        # Exact ids are unique; the looser tests only count if they find one monitor.
        if found and (position < 2 or len(found) == 1):
            return found[0]
    return None


def migrate(stored, connected):
    """The id to store for a stored one: the matched monitor's id if it identifies the
    monitor better (a legacy id, or an id without serial number when the EDID has one);
    otherwise `stored`, never an id with less information."""
    index = index_of(stored, connected)
    if index is None or connected[index].id == stored:
        return stored
    monitor = connected[index]
    better = monitor.legacy_id == stored or (
        model(stored) is not None and not has_serial(stored) and has_serial(monitor.id))
    return monitor.id if better else stored


def to_store(stored, selected_id, unchanged):
    """The monitor to store when the settings dialog is saved: the stored one while its
    preselected entry is unchanged (it may not be connected right now), else the selected
    entry's id; with several monitors that is a monitor's id even for the primary one,
    because the primary monitor can change."""
    return stored if unchanged and stored else (selected_id or PRIMARY)


_NUMBERED = re.compile(r"^(.*\S) #\d+$")
_MODEL = re.compile(r"^([A-Z]{3}[0-9A-F]{4})(-.+)?$")


def unnumbered(monitor_id):
    """An id without its " #<number>" suffix."""
    match = _NUMBERED.match(monitor_id)
    return match.group(1) if match else monitor_id


def model(monitor_id):
    """The model ("DEL4123") of an EDID id ("DEL4123-7Y2KX13 #2"), None for other ids."""
    match = _MODEL.match(unnumbered(monitor_id))
    return match.group(1) if match else None


def has_serial(monitor_id):
    match = _MODEL.match(unnumbered(monitor_id))
    return bool(match and match.group(2))
