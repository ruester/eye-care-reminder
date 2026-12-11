import unittest

from eye_care_reminder import monitors, translations

DE = translations.GERMAN


class MonitorsTests(unittest.TestCase):
    def test_ids_are_the_model_or_numbered_if_empty_or_shared(self):
        connected = monitors.monitors([
            ("DEL", "DELL U2720Q", True),
            ("", "", False),
            ("AOC", "24G2", False),
            ("AOC", "24G2", False),
            (None, "27UL850", False),
        ])
        self.assertEqual(["DEL DELL U2720Q", "#2", "AOC 24G2 #3", "AOC 24G2 #4", "27UL850"],
                         [m.id for m in connected])
        self.assertEqual([1, 2, 3, 4, 5], [m.number for m in connected])
        self.assertEqual([True, False, False, False, False], [m.primary for m in connected])

    def test_one_monitor_offers_only_the_primary_monitor(self):
        connected = monitors.monitors([("DEL", "U2720Q", True)])
        self.assertEqual([("", "Hauptbildschirm")], [tuple(o) for o in monitors.options(connected, DE)])
        self.assertEqual([("", "Hauptbildschirm")], [tuple(o) for o in monitors.options([], DE)])

    def test_several_monitors_are_only_numbered(self):
        connected = monitors.monitors([("DEL", "U2720Q", False), ("AOC", "24G2", True)])
        self.assertEqual([("DEL U2720Q", "Bildschirm 1"), ("AOC 24G2", "Bildschirm 2")],
                         [tuple(o) for o in monitors.options(connected, DE)])
        self.assertEqual("Monitor 2", monitors.options(connected, translations.ENGLISH)[1].text)

    def test_selected_index(self):
        connected = monitors.monitors([("DEL", "U2720Q", False), ("AOC", "24G2", True), ("LG", "27UL850", False)])
        self.assertEqual(2, monitors.selected_index(connected, "LG 27UL850"))
        self.assertEqual(1, monitors.selected_index(connected, ""))  # primary
        self.assertEqual(1, monitors.selected_index(connected, "BenQ GW2480"))  # not connected: primary
        self.assertEqual(0, monitors.selected_index(monitors.monitors([("DEL", "U2720Q", True)]), "LG 27UL850"))
        self.assertEqual(0, monitors.selected_index([], ""))

    def test_index_of(self):
        connected = monitors.monitors([("DEL", "U2720Q", True), ("AOC", "24G2", False)])
        self.assertEqual(1, monitors.index_of("AOC 24G2", connected))
        self.assertIsNone(monitors.index_of("", connected))
        self.assertIsNone(monitors.index_of("LG 27UL850", connected))


if __name__ == "__main__":
    unittest.main()
