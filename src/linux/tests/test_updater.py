import hashlib
import io
import os
import tempfile
import unittest
from unittest import mock

from eye_care_reminder import updater, updates
from test_updates import release

INSTALLER = b"#!/bin/sh\necho installer\n"


class FakeResponse(io.BytesIO):
    def __enter__(self):
        return self

    def __exit__(self, *_):
        self.close()


class UpdaterTests(unittest.TestCase):
    """Download and verification with a fake GitHub (no network)."""

    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.updater = updater.Updater("1.5.1", self.temp.name, lambda _: None)
        self.updater.folder = os.path.join(self.temp.name, "updates")
        self.digest = "sha256:" + hashlib.sha256(INSTALLER).hexdigest()

    def serve(self, digest, payload=INSTALLER, tag="v1.6.0"):
        def urlopen(request, timeout):
            self.assertTrue(request.get_header("User-agent").startswith("EyeCareReminder/1.5.1"))
            if request.full_url == updates.LATEST_RELEASE_URL:
                return FakeResponse(release(tag=tag, digest=digest).encode())
            self.assertTrue(request.full_url.endswith("/eye-care-reminder-1.6.0-linux.bin"))
            return FakeResponse(payload)
        return mock.patch("urllib.request.urlopen", urlopen)

    def test_downloads_a_newer_release(self):
        with self.serve(self.digest):
            found = self.updater._find_and_download()
        self.assertEqual((1, 6, 0), found.version)
        with open(os.path.join(self.updater.folder, found.name), "rb") as f:
            self.assertEqual(INSTALLER, f.read())

    def test_discards_a_download_with_the_wrong_digest(self):
        with self.serve(self.digest, payload=b"tampered"):
            with self.assertRaises(updater.DownloadError):
                self.updater._find_and_download()
        self.assertEqual([], os.listdir(self.updater.folder))

    def test_nothing_newer_removes_old_downloads(self):
        os.makedirs(self.updater.folder)
        open(os.path.join(self.updater.folder, "eye-care-reminder-1.5.0-linux.bin"), "w").close()
        with self.serve(self.digest, tag="v1.5.1"):
            self.assertIsNone(self.updater._find_and_download())
        self.assertEqual([], os.listdir(self.updater.folder))

    def test_install_runs_the_verified_installer_detached(self):
        with self.serve(self.digest):
            self.updater.ready = self.updater._find_and_download()
        with mock.patch("subprocess.Popen") as popen:
            self.assertTrue(self.updater.install())
        args, kwargs = popen.call_args
        self.assertEqual(["sh", os.path.join(self.updater.folder, "eye-care-reminder-1.6.0-linux.bin")], args[0])
        self.assertTrue(kwargs["start_new_session"])

    def test_install_refuses_a_changed_file(self):
        with self.serve(self.digest):
            self.updater.ready = self.updater._find_and_download()
        with open(os.path.join(self.updater.folder, self.updater.ready.name), "ab") as f:
            f.write(b"changed")
        with mock.patch("subprocess.Popen") as popen:
            self.assertFalse(self.updater.install())
        popen.assert_not_called()
        self.assertIsNone(self.updater.ready)

    def test_states(self):
        changes = []
        self.updater.listeners.append(lambda: changes.append(self.updater.state))
        self.assertEqual(updates.NOT_CHECKED, self.updater.state)
        with mock.patch("threading.Thread") as thread:
            self.updater.check_if_stale()  # never checked
            thread.return_value.start.assert_called_once()
        self.assertEqual(updates.CHECKING, self.updater.state)
        self.updater._done(None, False)
        self.assertEqual(updates.UP_TO_DATE, self.updater.state)
        with mock.patch("threading.Thread") as thread:
            self.updater.check_if_stale()  # just checked
            thread.assert_not_called()
        found = updates.Release((1, 6, 0), "eye-care-reminder-1.6.0-linux.bin", "https://example.invalid/", None)
        self.updater._done(found, False)
        self.assertEqual(updates.AVAILABLE, self.updater.state)
        self.updater._done(None, True)  # offline: the download is still there
        self.assertEqual(updates.AVAILABLE, self.updater.state)
        self.updater.ready = None
        self.updater._done(None, True)
        self.assertEqual(updates.FAILED, self.updater.state)
        self.assertEqual([updates.CHECKING, updates.UP_TO_DATE, updates.AVAILABLE, updates.AVAILABLE, updates.FAILED],
                         changes)

    def test_development_builds_and_root_installs_dont_check(self):
        development = updater.Updater("0.0.0", self.temp.name, lambda _: None)
        self.assertEqual(updates.DISABLED, development.state)
        with mock.patch("os.access", return_value=False):
            root = updater.Updater("1.5.1", "/opt/eye-care-reminder", lambda _: None)
        self.assertEqual(updates.BY_ADMINISTRATOR, root.state)
        with mock.patch("threading.Thread") as thread:
            development.check()
            root.check_if_stale()
            thread.assert_not_called()

    def test_cache_folder(self):
        self.assertEqual("/c/eye-care-reminder/updates", updater.cache_folder({"XDG_CACHE_HOME": "/c"}))
        self.assertEqual("/h/.cache/eye-care-reminder/updates", updater.cache_folder({"HOME": "/h"}))


if __name__ == "__main__":
    unittest.main()
