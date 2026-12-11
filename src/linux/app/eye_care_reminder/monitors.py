"""Monitor choice for the reminder popup (GTK-free, unit tested).

The setting `monitor` stores a monitor's id; "" (the default) means the primary
monitor, also used when the stored one is not connected. An id is the monitor's
manufacturer and model ("DELL U2720Q"), with " #<number>" appended if it is
empty or shared by several monitors. Monitors are numbered from 1 in the order
GDK lists them.
"""

from collections import namedtuple

PRIMARY = ""

# id: stored setting; number: 1-based; primary: whether it is the primary monitor.
Monitor = namedtuple("Monitor", "id number primary")

# A drop-down entry: id to store, text to show.
Option = namedtuple("Option", "id text")


def monitors(details):
    """details: (manufacturer, model, is_primary) per monitor in GDK order -> [Monitor]."""
    names = [" ".join(part.strip() for part in (manufacturer, model) if part and part.strip())
             for manufacturer, model, _ in details]
    result = []
    for index, (name, (_, _, primary)) in enumerate(zip(names, details)):
        number = index + 1
        unique = name and names.count(name) == 1
        result.append(Monitor(name if unique else ("%s #%d" % (name, number)).strip(), number, bool(primary)))
    return result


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
    """Index of the monitor to show the popup on, or None for the primary one."""
    for index, monitor in enumerate(connected):
        if monitor_id and monitor.id == monitor_id:
            return index
    return None
