import unittest

from eye_care_reminder import monitors, translations

DE = translations.GERMAN


class MonitorsTests(unittest.TestCase):
    def test_ids_are_the_model_or_numbered_if_empty_or_shared(self):
        connected = monitors.monitors([
            (None, "DEL", "DELL U2720Q", True),
            (None, "", "", False),
            (None, "AOC", "24G2", False),
            (None, "AOC", "24G2", False),
            (None, None, "27UL850", False),
        ])
        self.assertEqual(["DEL DELL U2720Q", "#2", "AOC 24G2 #3", "AOC 24G2 #4", "27UL850"],
                         [m.id for m in connected])
        self.assertEqual([1, 2, 3, 4, 5], [m.number for m in connected])
        self.assertEqual([True, False, False, False, False], [m.primary for m in connected])

    def test_one_monitor_offers_only_the_primary_monitor(self):
        connected = monitors.monitors([(None, "DEL", "U2720Q", True)])
        self.assertEqual([("", "Hauptbildschirm")], [tuple(o) for o in monitors.options(connected, DE)])
        self.assertEqual([("", "Hauptbildschirm")], [tuple(o) for o in monitors.options([], DE)])

    def test_several_monitors_are_only_numbered(self):
        connected = monitors.monitors([(None, "DEL", "U2720Q", False), (None, "AOC", "24G2", True)])
        self.assertEqual([("DEL U2720Q", "Bildschirm 1"), ("AOC 24G2", "Bildschirm 2")],
                         [tuple(o) for o in monitors.options(connected, DE)])
        self.assertEqual("Monitor 2", monitors.options(connected, translations.ENGLISH)[1].text)

    def test_selected_index(self):
        connected = monitors.monitors([(None, "DEL", "U2720Q", False), (None, "AOC", "24G2", True),
                                       (None, "LG", "27UL850", False)])
        self.assertEqual(2, monitors.selected_index(connected, "LG 27UL850"))
        self.assertEqual(1, monitors.selected_index(connected, ""))  # primary
        self.assertEqual(1, monitors.selected_index(connected, "BenQ GW2480"))  # not connected: primary
        self.assertEqual(0, monitors.selected_index(monitors.monitors([(None, "DEL", "U2720Q", True)]), "LG 27UL850"))
        self.assertEqual(0, monitors.selected_index([], ""))

    def test_edid_ids(self):
        connected = monitors.monitors([
            ("DEL4123-7Y2KX13", "DEL", "DP-1", True),
            ("AOC2402", "AOC", "HDMI-1", False),
            ("AOC2402", "AOC", "HDMI-2", False),
            (None, "LG", "DP-2", False),
        ])
        self.assertEqual(["DEL4123-7Y2KX13", "AOC2402 #2", "AOC2402 #3", "LG DP-2"], [m.id for m in connected])
        self.assertEqual(["DEL DP-1", "AOC HDMI-1", "AOC HDMI-2", "LG DP-2"], [m.legacy_id for m in connected])

    def test_replugged_monitor_is_found_again_on_another_port(self):
        before = monitors.monitors([(None, "DEL", "eDP-1", True), ("DEL4123-7Y2KX13", "DEL", "DP-1", False)])
        stored = before[1].id
        self.assertIsNone(monitors.index_of(stored, monitors.monitors([(None, "DEL", "eDP-1", True)])))
        after = monitors.monitors([(None, "DEL", "eDP-1", True), (None, "AOC", "DP-1", False),
                                   ("DEL4123-7Y2KX13", "DEL", "DP-2", False)])
        self.assertEqual(2, monitors.index_of(stored, after))

    def test_legacy_ids_still_match_and_migrate(self):
        connected = monitors.monitors([(None, "LG", "eDP-1", True), ("DEL4123-7Y2KX13", "DEL", "DP-1", False)])
        self.assertEqual(1, monitors.index_of("DEL DP-1", connected))
        self.assertEqual(1, monitors.selected_index(connected, "DEL DP-1"))
        self.assertEqual("DEL4123-7Y2KX13", monitors.migrate("DEL DP-1", connected))
        self.assertEqual("DEL4123-7Y2KX13", monitors.migrate("DEL4123-7Y2KX13", connected))
        self.assertEqual("BNQ DP-3", monitors.migrate("BNQ DP-3", connected))  # not connected: kept
        self.assertEqual("", monitors.migrate("", connected))

    def test_index_of(self):
        connected = monitors.monitors([(None, "DEL", "U2720Q", True), (None, "AOC", "24G2", False)])
        self.assertEqual(1, monitors.index_of("AOC 24G2", connected))
        self.assertIsNone(monitors.index_of("", connected))
        self.assertIsNone(monitors.index_of("LG 27UL850", connected))

    def test_same_monitor_with_or_without_serial_number_matches(self):
        with_serial = monitors.monitors([(None, "LG", "eDP-1", True), ("DEL4123-7Y2KX13", "DEL", "DP-1", False)])
        without_serial = monitors.monitors([(None, "LG", "eDP-1", True), ("DEL4123", "DEL", "DP-2", False)])
        self.assertEqual(1, monitors.index_of("DEL4123", with_serial))
        self.assertEqual("DEL4123-7Y2KX13", monitors.migrate("DEL4123", with_serial))
        self.assertEqual(1, monitors.index_of("DEL4123-7Y2KX13", without_serial))
        self.assertEqual("DEL4123-7Y2KX13", monitors.migrate("DEL4123-7Y2KX13", without_serial))

    def test_other_monitor_of_the_model_or_an_ambiguous_model_does_not_match(self):
        other = monitors.monitors([(None, "LG", "eDP-1", True), ("DEL4123-AAAAAAA", "DEL", "DP-1", False)])
        two = monitors.monitors([("DEL4123-AAAAAAA", "DEL", "DP-1", True), ("DEL4123-BBBBBBB", "DEL", "DP-2", False)])
        self.assertIsNone(monitors.index_of("DEL4123-7Y2KX13", other))
        self.assertIsNone(monitors.index_of("DEL4123", two))

    def test_numbered_id_matches_the_only_remaining_monitor_with_that_id(self):
        connected = monitors.monitors([(None, "LG", "eDP-1", True), ("DEL4123", "DEL", "DP-3", False)])
        self.assertEqual(1, monitors.index_of("DEL4123 #2", connected))
        self.assertEqual("DEL4123 #2", monitors.migrate("DEL4123 #2", connected))

    def test_unnumbered_and_model(self):
        cases = [("DEL4123-7Y2KX13 #2", "DEL4123-7Y2KX13", "DEL4123", True), ("DEL4123", "DEL4123", "DEL4123", False),
                 ("DEL DP-1", "DEL DP-1", None, False), ("del4123", "del4123", None, False),
                 ("DEL4123 #", "DEL4123 #", None, False)]
        for monitor_id, plain, model, serial in cases:
            with self.subTest(monitor_id):
                self.assertEqual(plain, monitors.unnumbered(monitor_id))
                self.assertEqual(model, monitors.model(monitor_id))
                self.assertEqual(serial, monitors.has_serial(monitor_id))

    def test_to_store(self):
        self.assertEqual("DEL4123-7Y2KX13", monitors.to_store("DEL4123-7Y2KX13", "LG eDP-1", True))
        # Unchanged primary with several monitors: the monitor shown selected is pinned.
        self.assertEqual("DEL4123-7Y2KX13", monitors.to_store("", "DEL4123-7Y2KX13", True))
        self.assertEqual("", monitors.to_store("", "", True))
        self.assertEqual("DEL4123-7Y2KX13", monitors.to_store("DEL4123-7Y2KX13", "", True))
        self.assertEqual("LG eDP-1", monitors.to_store("DEL4123-7Y2KX13", "LG eDP-1", False))


if __name__ == "__main__":
    unittest.main()
