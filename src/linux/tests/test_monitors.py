import unittest

from eye_care_reminder import monitors, translations

EN = translations.ENGLISH


class MonitorsTests(unittest.TestCase):
    def test_ids_are_the_model_or_numbered_if_empty_or_shared(self):
        connected = monitors.monitors([
            ("DEL", "DELL U2720Q", 2560, 1440),
            ("", "", 1920, 1080),
            ("AOC", "24G2", 1920, 1080),
            ("AOC", "24G2", 1920, 1080),
        ])
        self.assertEqual(["DEL DELL U2720Q", "#2", "AOC 24G2 #3", "AOC 24G2 #4"], [m.id for m in connected])
        self.assertEqual([1, 2, 3, 4], [m.number for m in connected])

    def test_none_parts_are_skipped(self):
        self.assertEqual("24G2", monitors.monitors([(None, "24G2", 1, 1)])[0].id)

    def test_label(self):
        first, second = monitors.monitors([("DEL", "U2720Q", 2560, 1440), (None, None, 1920, 1080)])
        self.assertEqual("Monitor 1: DEL U2720Q (2560 × 1440)", monitors.label(first, EN))
        self.assertEqual("Monitor 2 (1920 × 1080)", monitors.label(second, EN))
        self.assertEqual("Bildschirm 2 (1920 × 1080)", monitors.label(second, translations.GERMAN))

    def test_one_monitor_offers_only_the_primary_monitor(self):
        connected = monitors.monitors([("DEL", "U2720Q", 2560, 1440)])
        self.assertEqual([monitors.Option("", "Primary monitor")], monitors.options(connected, "", EN))
        # A stored monitor that is missing doesn't add an entry either.
        self.assertEqual(1, len(monitors.options(connected, "AOC 24G2", EN)))
        self.assertEqual(1, len(monitors.options([], "", EN)))

    def test_several_monitors(self):
        connected = monitors.monitors([("DEL", "U2720Q", 2560, 1440), ("AOC", "24G2", 1920, 1080)])
        self.assertEqual(
            [("", "Primary monitor"),
             ("DEL U2720Q", "Monitor 1: DEL U2720Q (2560 × 1440)"),
             ("AOC 24G2", "Monitor 2: AOC 24G2 (1920 × 1080)")],
            [tuple(option) for option in monitors.options(connected, "AOC 24G2", EN)])

    def test_missing_stored_monitor_is_kept_as_an_entry(self):
        connected = monitors.monitors([("DEL", "U2720Q", 2560, 1440), ("AOC", "24G2", 1920, 1080)])
        self.assertEqual(("LG 27UL850", "LG 27UL850 (not connected)"),
                         tuple(monitors.options(connected, "LG 27UL850", EN)[-1]))
        self.assertEqual("AOC 24G2 (not connected)", monitors.missing_label("AOC 24G2 #4", EN))
        self.assertEqual("Monitor 3 (not connected)", monitors.missing_label("#3", EN))
        self.assertEqual("Monitor #A (not connected)", monitors.missing_label("Monitor #A", EN))

    def test_index_of(self):
        connected = monitors.monitors([("DEL", "U2720Q", 1, 1), ("AOC", "24G2", 1, 1)])
        self.assertEqual(1, monitors.index_of("AOC 24G2", connected))
        self.assertIsNone(monitors.index_of("", connected))
        self.assertIsNone(monitors.index_of("LG 27UL850", connected))


if __name__ == "__main__":
    unittest.main()
