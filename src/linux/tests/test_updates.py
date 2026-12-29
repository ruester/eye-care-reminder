import json
import unittest

from eye_care_reminder import translations, updates

DIGEST = "sha256:0123456789ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef"
BASE = "https://github.com/ruester/eye-care-reminder/releases/download/v1.6.0/"


def release(tag="v1.6.0", draft=False, prerelease=False, asset_name="eye-care-reminder-1.6.0-linux.bin",
            digest=DIGEST):
    """A GitHub "latest release" response (same cases as UpdatesTests.cs)."""
    return json.dumps({
        "tag_name": tag, "draft": draft, "prerelease": prerelease, "body": "notes",
        "assets": [
            {"name": "eye-care-reminder-1.6.0-windows-x64.msi",
             "browser_download_url": BASE + "eye-care-reminder-1.6.0-windows-x64.msi"},
            {"name": asset_name, "digest": digest, "browser_download_url": BASE + asset_name},
        ]})


class UpdatesTests(unittest.TestCase):
    def test_finds_the_linux_installer(self):
        found = updates.parse(release(), updates.linux_asset_name)
        self.assertEqual((1, 6, 0), found.version)
        self.assertEqual("eye-care-reminder-1.6.0-linux.bin", found.name)
        self.assertEqual(BASE + "eye-care-reminder-1.6.0-linux.bin", found.url)
        self.assertEqual("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", found.sha256)

    def test_digest_is_optional(self):
        self.assertIsNone(updates.parse(release(digest=None), updates.linux_asset_name).sha256)
        self.assertIsNone(updates.parse(release(digest="md5:abc"), updates.linux_asset_name).sha256)

    def test_invalid_responses(self):
        for text in ("not json", "[]", '{"tag_name": "v1.6.0"}'):
            self.assertIsNone(updates.parse(text, updates.linux_asset_name), text)

    def test_ignores_drafts_prereleases_bad_tags_and_missing_assets(self):
        self.assertIsNone(updates.parse(release(draft=True), updates.linux_asset_name))
        self.assertIsNone(updates.parse(release(prerelease=True), updates.linux_asset_name))
        self.assertIsNone(updates.parse(release(tag="1.6.0"), updates.linux_asset_name))
        self.assertIsNone(updates.parse(release(asset_name="other.bin"), updates.linux_asset_name))

    def test_parse_tag(self):
        self.assertEqual((1, 6, 0), updates.parse_tag("v1.6.0"))
        self.assertEqual((10, 0, 12), updates.parse_tag("v10.0.12"))
        for tag in ("1.6.0", "v1.6", "v1.6.0-rc1", "v1.x.0", "", None):
            self.assertIsNone(updates.parse_tag(tag), tag)
        self.assertEqual((1, 5, 1), updates.parse_version("1.5.1\n"))

    def test_is_newer(self):
        self.assertTrue(updates.is_newer((1, 5, 1), (1, 6, 0)))
        self.assertTrue(updates.is_newer((1, 5, 1), (1, 5, 2)))
        self.assertFalse(updates.is_newer((1, 5, 1), (1, 5, 1)))
        self.assertFalse(updates.is_newer((1, 6, 0), (1, 5, 9)))
        self.assertTrue(updates.is_newer((1, 9, 0), (1, 10, 0)))
        self.assertFalse(updates.is_newer((1, 5, 1), None))

    def test_development_builds_dont_update(self):
        self.assertTrue(updates.is_development_build((0, 0, 123)))
        self.assertTrue(updates.is_development_build(None))
        self.assertFalse(updates.is_development_build((1, 5, 1)))
        self.assertFalse(updates.is_development_build((0, 1, 0)))

    def test_status_text(self):
        de = translations.GERMAN
        self.assertIsNone(updates.status_text(updates.DISABLED, None, de))
        self.assertEqual("Suche nach Updates...", updates.status_text(updates.NOT_CHECKED, None, de))
        self.assertEqual("Suche nach Updates...", updates.status_text(updates.CHECKING, None, de))
        self.assertEqual("Ihre Version ist aktuell.", updates.status_text(updates.UP_TO_DATE, None, de))
        self.assertEqual("Version 1.6.2 ist verfügbar.", updates.status_text(updates.AVAILABLE, (1, 6, 2), de))
        self.assertEqual("Die Suche nach Updates ist fehlgeschlagen.", updates.status_text(updates.FAILED, None, de))
        self.assertEqual("Updates installiert der Administrator.",
                         updates.status_text(updates.BY_ADMINISTRATOR, None, de))

    def test_is_stale(self):
        now = 1_000_000
        self.assertTrue(updates.is_stale(None, now))
        self.assertFalse(updates.is_stale(now - 59 * 60, now))
        self.assertTrue(updates.is_stale(now - 60 * 60, now))
        self.assertTrue(updates.is_stale(now + 300, now))  # clock set back

    def test_linux_asset_name(self):
        self.assertEqual("eye-care-reminder-1.6.0-linux.bin", updates.linux_asset_name((1, 6, 0)))


if __name__ == "__main__":
    unittest.main()
