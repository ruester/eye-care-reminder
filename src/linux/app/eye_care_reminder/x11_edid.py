"""The EDID of each connected X11 output (RandR "EDID" property), read with ctypes.

GTK 3 doesn't expose EDIDs (on X11 it only reports the vendor code and the connector
name, which is the output name here). libX11 and libXrandr are dependencies of GTK 3,
so they are installed wherever the app runs on X11. Any failure returns what was read
so far; the app then uses GDK's manufacturer and model (see monitors.py).
"""

import ctypes
import ctypes.util

_RR_CONNECTED = 0
_ANY_PROPERTY_TYPE = 0
_EDID_LENGTH = 128


class _ScreenResources(ctypes.Structure):
    _fields_ = [
        ("timestamp", ctypes.c_ulong),
        ("config_timestamp", ctypes.c_ulong),
        ("ncrtc", ctypes.c_int),
        ("crtcs", ctypes.POINTER(ctypes.c_ulong)),
        ("noutput", ctypes.c_int),
        ("outputs", ctypes.POINTER(ctypes.c_ulong)),
    ]


class _OutputInfo(ctypes.Structure):
    # Only the leading fields that are read; the library allocates the whole struct.
    _fields_ = [
        ("timestamp", ctypes.c_ulong),
        ("crtc", ctypes.c_ulong),
        ("name", ctypes.c_char_p),
        ("name_len", ctypes.c_int),
        ("mm_width", ctypes.c_ulong),
        ("mm_height", ctypes.c_ulong),
        ("connection", ctypes.c_ushort),
    ]


_libraries = {}


def _load():
    if not _libraries:
        x11 = ctypes.CDLL(ctypes.util.find_library("X11") or "libX11.so.6")
        xrandr = ctypes.CDLL(ctypes.util.find_library("Xrandr") or "libXrandr.so.2")
        x11.XOpenDisplay.restype = ctypes.c_void_p
        x11.XOpenDisplay.argtypes = [ctypes.c_char_p]
        x11.XCloseDisplay.argtypes = [ctypes.c_void_p]
        x11.XDefaultRootWindow.restype = ctypes.c_ulong
        x11.XDefaultRootWindow.argtypes = [ctypes.c_void_p]
        x11.XInternAtom.restype = ctypes.c_ulong
        x11.XInternAtom.argtypes = [ctypes.c_void_p, ctypes.c_char_p, ctypes.c_int]
        x11.XFree.argtypes = [ctypes.c_void_p]
        xrandr.XRRGetScreenResourcesCurrent.restype = ctypes.POINTER(_ScreenResources)
        xrandr.XRRGetScreenResourcesCurrent.argtypes = [ctypes.c_void_p, ctypes.c_ulong]
        xrandr.XRRFreeScreenResources.argtypes = [ctypes.POINTER(_ScreenResources)]
        xrandr.XRRGetOutputInfo.restype = ctypes.POINTER(_OutputInfo)
        xrandr.XRRGetOutputInfo.argtypes = [ctypes.c_void_p, ctypes.POINTER(_ScreenResources), ctypes.c_ulong]
        xrandr.XRRFreeOutputInfo.argtypes = [ctypes.POINTER(_OutputInfo)]
        xrandr.XRRGetOutputProperty.argtypes = [
            ctypes.c_void_p, ctypes.c_ulong, ctypes.c_ulong, ctypes.c_long, ctypes.c_long, ctypes.c_int,
            ctypes.c_int, ctypes.c_ulong, ctypes.POINTER(ctypes.c_ulong), ctypes.POINTER(ctypes.c_int),
            ctypes.POINTER(ctypes.c_ulong), ctypes.POINTER(ctypes.c_ulong),
            ctypes.POINTER(ctypes.POINTER(ctypes.c_ubyte))]
        _libraries.update(x11=x11, xrandr=xrandr)
    return _libraries["x11"], _libraries["xrandr"]


def output_edids(display_name=None):
    """{output name: EDID bytes} of the connected outputs that have an EDID."""
    result = {}
    try:
        x11, xrandr = _load()
    except OSError:
        return result
    display = x11.XOpenDisplay(display_name.encode() if display_name else None)
    if not display:
        return result
    try:
        edid_atom = x11.XInternAtom(display, b"EDID", True)
        if not edid_atom:  # no output has ever had an EDID
            return result
        resources = xrandr.XRRGetScreenResourcesCurrent(display, x11.XDefaultRootWindow(display))
        if not resources:
            return result
        try:
            for index in range(resources.contents.noutput):
                output = resources.contents.outputs[index]
                info = xrandr.XRRGetOutputInfo(display, resources, output)
                if not info:
                    continue
                try:
                    if info.contents.connection != _RR_CONNECTED:
                        continue
                    name = ctypes.string_at(info.contents.name, info.contents.name_len).decode("utf-8", "replace")
                finally:
                    xrandr.XRRFreeOutputInfo(info)
                data = _property(x11, xrandr, display, output, edid_atom)
                if data:
                    result[name] = data
        finally:
            xrandr.XRRFreeScreenResources(resources)
    finally:
        x11.XCloseDisplay(display)
    return result


def _property(x11, xrandr, display, output, atom):
    actual_type, actual_format = ctypes.c_ulong(), ctypes.c_int()
    items, bytes_after = ctypes.c_ulong(), ctypes.c_ulong()
    data = ctypes.POINTER(ctypes.c_ubyte)()
    status = xrandr.XRRGetOutputProperty(display, output, atom, 0, _EDID_LENGTH // 4, False, False,
                                         _ANY_PROPERTY_TYPE, ctypes.byref(actual_type), ctypes.byref(actual_format),
                                         ctypes.byref(items), ctypes.byref(bytes_after), ctypes.byref(data))
    if not data:
        return None
    try:
        if status != 0 or actual_format.value != 8:
            return None
        return bytes(data[:items.value])
    finally:
        x11.XFree(data)
