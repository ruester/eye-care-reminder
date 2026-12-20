import unittest

from eye_care_reminder import edid


def make_edid(vendor="DEL", product=0x4123, serial_number=0, serial_text=None):
    """A 128-byte EDID with the given vendor code, product code and serial numbers."""
    data = bytearray(128)
    data[0:8] = edid.HEADER
    code = 0
    for letter in vendor:
        code = (code << 5) | (ord(letter) - ord("A") + 1)
    data[8], data[9] = code >> 8, code & 0xFF
    data[10], data[11] = product & 0xFF, product >> 8
    data[12:16] = serial_number.to_bytes(4, "little")
    # Descriptors: the monitor name first, then the serial number (if any).
    data[54:72] = bytes((0, 0, 0, 0xFC, 0)) + b"DELL U2720Q\n  "
    if serial_text is not None:
        data[72:90] = bytes((0, 0, 0, 0xFF, 0)) + (serial_text.encode() + b"\n").ljust(13, b" ")
    return bytes(data)


class EdidTests(unittest.TestCase):
    def test_vendor_product_and_serial_text(self):
        self.assertEqual("DEL4123-7Y2KX13", edid.identify(make_edid(serial_number=0x12345678, serial_text="7Y2KX13")))

    def test_numeric_serial_without_serial_text(self):
        self.assertEqual("DEL4123-12345678", edid.identify(make_edid(serial_number=0x12345678)))
        self.assertEqual("GSM5B7F-0000ABCD", edid.identify(make_edid("GSM", 0x5B7F, 0xABCD)))

    def test_without_serial(self):
        self.assertEqual("AOC2402", edid.identify(make_edid("AOC", 0x2402)))
        self.assertEqual("AOC2402", edid.identify(make_edid("AOC", 0x2402, 0x01010101)))
        self.assertEqual("AOC2402", edid.identify(make_edid("AOC", 0x2402, serial_text="")))

    def test_invalid(self):
        valid = make_edid()
        self.assertIsNone(edid.identify(None))
        self.assertIsNone(edid.identify(b""))
        self.assertIsNone(edid.identify(valid[:127]))
        self.assertIsNone(edid.identify(b"\x00" * 128))
        self.assertIsNone(edid.identify(valid[:8] + b"\x00\x00" + valid[10:]))  # vendor letters out of range

    def test_longer_edid_with_extension_blocks(self):
        self.assertEqual("DEL4123-12345678", edid.identify(make_edid(serial_number=0x12345678) + bytes(128)))


if __name__ == "__main__":
    unittest.main()
