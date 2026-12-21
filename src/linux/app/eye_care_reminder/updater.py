"""Checks GitHub for a newer release a minute after the start and then every 12 hours, downloads
its .bin to $XDG_CACHE_HOME/eye-care-reminder/updates (verified against GitHub's SHA-256 digest)
and reports it on the GTK main loop; install() runs it, which upgrades and restarts the app.

Like the Windows app's Updater. Only for installs the user can write to (not root installs in
/opt) and never for development builds (0.0.x).
"""

import hashlib
import os
import subprocess
import sys
import threading
import urllib.request

from gi.repository import GLib

from . import updates

FIRST_CHECK_SECONDS = 60
CHECK_INTERVAL_SECONDS = 12 * 60 * 60
TIMEOUT_SECONDS = 60


def _log(text):
    print("eye-care-reminder: %s" % text, file=sys.stderr)


def cache_folder(environ=None):
    environ = os.environ if environ is None else environ
    cache = environ.get("XDG_CACHE_HOME") or os.path.join(environ.get("HOME", "~"), ".cache")
    return os.path.join(os.path.expanduser(cache), "eye-care-reminder", "updates")


def file_sha256(path):
    digest = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 16), b""):
            digest.update(block)
    return digest.hexdigest()


class Updater:
    def __init__(self, current_version, app_dir, on_ready):
        """current_version: "1.5.1"; on_ready(updates.Release) runs on the main loop."""
        self.current = updates.parse_version(current_version)
        self.app_dir = app_dir
        self.on_ready = on_ready
        self.ready = None
        self.checking = False
        self.folder = cache_folder()

    def start(self):
        if updates.is_development_build(self.current) or not os.access(self.app_dir, os.W_OK):
            return
        GLib.timeout_add_seconds(FIRST_CHECK_SECONDS, self._first_check)

    def _first_check(self):
        self.check()
        GLib.timeout_add_seconds(CHECK_INTERVAL_SECONDS, lambda: self.check() or True)
        return False

    def check(self):
        """Checks now in a background thread unless a check is running."""
        if self.checking:
            return
        self.checking = True
        threading.Thread(target=self._run, daemon=True).start()

    def _run(self):
        release = None
        try:
            release = self._find_and_download()
        except (OSError, ValueError) as error:  # urllib errors are OSErrors
            _log("update check failed: %s" % error)
        GLib.idle_add(self._done, release)

    def _done(self, release):
        self.checking = False
        if release is not None:
            self.ready = release
            self.on_ready(release)
        return False

    def _find_and_download(self):
        request = urllib.request.Request(updates.LATEST_RELEASE_URL, headers={
            "User-Agent": self._user_agent, "Accept": "application/vnd.github+json"})
        with urllib.request.urlopen(request, timeout=TIMEOUT_SECONDS) as response:  # nosec B310 - fixed https URL
            release = updates.parse(response.read().decode("utf-8"), updates.linux_asset_name)
        newer = release is not None and updates.is_newer(self.current, release.version)
        os.makedirs(self.folder, exist_ok=True)
        self._delete_other_files(release.name if newer else None)
        if not newer:
            return None
        path = os.path.join(self.folder, release.name)
        if os.path.exists(path) and (release.sha256 is None or file_sha256(path) == release.sha256):
            return release
        partial = path + ".part"
        request = urllib.request.Request(release.url, headers={"User-Agent": self._user_agent})
        with urllib.request.urlopen(request, timeout=TIMEOUT_SECONDS) as response, \
                open(partial, "wb") as f:  # nosec B310 - https URL from the GitHub API
            for block in iter(lambda: response.read(1 << 16), b""):
                f.write(block)
        if release.sha256 is not None and file_sha256(partial) != release.sha256:
            os.remove(partial)
            _log("update %s: SHA-256 mismatch, discarded" % release.name)
            return None
        os.replace(partial, path)
        return release

    @property
    def _user_agent(self):
        return "EyeCareReminder/%d.%d.%d" % self.current

    def _delete_other_files(self, keep):
        for name in os.listdir(self.folder):
            if keep is None or not name.startswith(keep):
                os.remove(os.path.join(self.folder, name))

    def install(self):
        """Runs the downloaded installer (it stops this app, upgrades and starts it again);
        False if it is gone or changed."""
        release = self.ready
        if release is None:
            return False
        path = os.path.join(self.folder, release.name)
        if not os.path.exists(path) or (release.sha256 is not None and file_sha256(path) != release.sha256):
            _log("update %s is missing or changed: not installed" % release.name)
            self.ready = None
            return False
        log_path = os.path.join(self.folder, "install.log")
        with open(log_path, "wb") as log:
            subprocess.Popen(["sh", path], stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT,
                             start_new_session=True, cwd=self.folder)  # nosec B603 B607 - our verified installer
        return True
