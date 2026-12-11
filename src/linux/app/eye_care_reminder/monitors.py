"""Monitor choice for the reminder popup (GTK-free, unit tested).

The setting `monitor` stores a monitor's id; "" (the default) means the primary
monitor. An id is the monitor's manufacturer and model ("DELL U2720Q"), with
" #<number>" appended if it is empty or shared by several monitors. The
numbers are 1-based in the order GDK lists the monitors.
"""

from collections import namedtuple

PRIMARY = ""

# id: stored setting; number: 1-based; name: manufacturer and model (may be "");
# width/height: size in pixels.
Monitor = namedtuple("Monitor", "id number name width height")

# A drop-down entry: id to store, text to show.
Option = namedtuple("Option", "id text")


def monitors(details):
    """details: (manufacturer, model, width, height) per monitor in GDK order -> [Monitor]."""
    names = [" ".join(part.strip() for part in (manufacturer, model) if part and part.strip())
             for manufacturer, model, _, _ in details]
    result = []
    for index, (name, (_, _, width, height)) in enumerate(zip(names, details)):
        number = index + 1
        unique = name and names.count(name) == 1
        result.append(Monitor(name if unique else ("%s #%d" % (name, number)).strip(),
                              number, name, width, height))
    return result


def label(monitor, texts):
    """"Monitor 2: DELL U2720Q (2560 × 1440)" """
    text = texts.monitor_name.format(monitor.number)
    if monitor.name:
        text += ": " + monitor.name
    return "%s (%d × %d)" % (text, monitor.width, monitor.height)


def missing_label(monitor_id, texts):
    """Name of a stored monitor that is not connected: its model, else "Monitor <n>"."""
    name, separator, number = monitor_id.rpartition("#")
    if separator and number.isdigit():  # "<name> #<number>" or "#<number>"
        name = name.strip()
    else:
        name = monitor_id
    if name:
        return texts.monitor_not_connected.format(name)
    return texts.monitor_not_connected.format(texts.monitor_name.format(number))


def options(connected, selected, texts):
    """Drop-down entries: the primary monitor (default), and with more than one monitor
    each of them plus the selected one if it is not connected."""
    result = [Option(PRIMARY, texts.primary_monitor)]
    if len(connected) <= 1:
        return result
    result += [Option(monitor.id, label(monitor, texts)) for monitor in connected]
    if selected and selected not in (monitor.id for monitor in connected):
        result.append(Option(selected, missing_label(selected, texts)))
    return result


def index_of(monitor_id, connected):
    """Index of the monitor to show the popup on, or None for the primary one."""
    for index, monitor in enumerate(connected):
        if monitor_id and monitor.id == monitor_id:
            return index
    return None
