import unittest

from eye_care_reminder import corners, translations


class CornersTest(unittest.TestCase):
    # A work area right of a 1920px primary monitor, above a 40px panel.
    AREA = (1920, 0, 2560, 1400)

    def test_position(self):
        size = (400, 100)
        self.assertEqual((1932, 12), corners.position(corners.TOP_LEFT, self.AREA, size, 12))
        self.assertEqual((4068, 12), corners.position(corners.TOP_RIGHT, self.AREA, size, 12))
        self.assertEqual((1932, 1288), corners.position(corners.BOTTOM_LEFT, self.AREA, size, 12))
        self.assertEqual((4068, 1288), corners.position(corners.BOTTOM_RIGHT, self.AREA, size, 12))

    def test_from_setting(self):
        for corner in corners.ALL:
            self.assertEqual(corner, corners.from_setting(corner))
        for invalid in (None, "", "middle", "Top-Left"):
            self.assertEqual(corners.BOTTOM_RIGHT, corners.from_setting(invalid))

    def test_default_is_bottom_right(self):
        self.assertEqual(corners.BOTTOM_RIGHT, corners.DEFAULT)

    def test_list_order(self):
        self.assertEqual(["Oben links", "Oben rechts", "Unten links", "Unten rechts"],
                         [corners.text(corner, translations.GERMAN) for corner in corners.ALL])

    def test_same_codes_as_windows(self):
        self.assertEqual(("top-left", "top-right", "bottom-left", "bottom-right"), corners.ALL)


if __name__ == "__main__":
    unittest.main()
