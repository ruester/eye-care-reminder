"""Monitor identity from its EDID (GTK-free, unit tested; same rules as Edid.cs on Windows).

The id is the PNP vendor code and the product code ("DEL4123"), followed by "-" and the
serial number if the EDID has one ("DEL4123-7Y2KX13"): the serial number descriptor, else
the numeric serial number. It identifies the monitor itself, whichever port it is
plugged into.
"""

HEADER = bytes((0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00))
LENGTH = 128
_DESCRIPTORS = (54, 72, 90, 108)
_SERIAL_DESCRIPTOR = 0xFF
_DUMMY_SERIALS = (0, 0x01010101)


def identify(data):
    """The id of an EDID (bytes), or None if it isn't one."""
    if not data or len(data) < LENGTH or bytes(data[:8]) != HEADER:
        return None
    vendor = (data[8] << 8) | data[9]
    letters = [(vendor >> shift) & 0x1F for shift in (10, 5, 0)]
    if not all(1 <= letter <= 26 for letter in letters):
        return None
    result = "".join(chr(ord("A") + letter - 1) for letter in letters) + "%04X" % (data[10] | (data[11] << 8))
    serial = _serial(data)
    return result + "-" + serial if serial else result


def _serial(data):
    for offset in _DESCRIPTORS:
        block = data[offset:offset + 18]
        if block[0] == 0 and block[1] == 0 and block[2] == 0 and block[3] == _SERIAL_DESCRIPTOR:
            text = "".join(chr(b) for b in block[5:18] if 0x20 < b < 0x7F)
            if text:
                return text
    number = data[12] | (data[13] << 8) | (data[14] << 16) | (data[15] << 24)
    return "%08X" % number if number not in _DUMMY_SERIALS else ""
