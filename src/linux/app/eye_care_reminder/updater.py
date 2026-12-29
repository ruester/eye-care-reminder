"""Checks GitHub for a newer release a minute after the start and then every 12 hours, downloads
its .bin to $XDG_CACHE_HOME/eye-care-reminder/updates (verified against GitHub's SHA-256 digest)
and reports it on the GTK main loop; install() runs it, which upgrades and restarts the app.

Like the Windows app's Updater. Only for installs the user can write to (not root installs in
/opt: state BY_ADMINISTRATOR) and never for development builds (0.0.x: state DISABLED). The
state is shown in the settings dialog, whose opening checks again if the last check is an hour
old (check_if_stale).
"""

import hashlib
import os
import subprocess
import sys
import threading
import time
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


class DownloadError(ValueError):
    """The downloaded installer doesn't match GitHub's digest."""


class Updater:
    def __init__(self, current_version, app_dir, on_ready):
        """current_version: "1.5.1"; on_ready(updates.Release) runs on the main loop."""
        self.current = updates.parse_version(current_version)
        self.app_dir = app_dir
        self.on_ready = on_ready
        self.ready = None
        self.checking = False
        self.last_check = None
        self.folder = cache_folder()
        # Called on the main loop when state or ready changes (settings dialog, tray menu).
        self.listeners = []
        if updates.is_development_build(self.current):
            self.state = updates.DISABLED
        elif not os.access(app_dir, os.W_OK):
            self.state = updates.BY_ADMINISTRATOR
        else:
            self.state = updates.NOT_CHECKED

    @property
    def can_update(self):
        return self.state not in (updates.DISABLED, updates.BY_ADMINISTRATOR)

    def start(self):
        if not self.can_update:
            return
        GLib.timeout_add_seconds(FIRST_CHECK_SECONDS, self._first_check)

    def _first_check(self):
        self.check()
        GLib.timeout_add_seconds(CHECK_INTERVAL_SECONDS, lambda: self.check() or True)
        return False

    def check(self):
        """Checks now in a background thread unless a check is running."""
        if self.checking or not self.can_update:
            return
        self.checking = True
        self._set_state(updates.CHECKING)
        threading.Thread(target=self._run, daemon=True).start()

    def check_if_stale(self):
        """Checks now if the last check is an hour old or there was none (the settings open)."""
        if updates.is_stale(self.last_check, time.time()):
            self.check()

    def _run(self):
        release, failed = None, False
        try:
            release = self._find_and_download()
        except (OSError, ValueError) as error:  # urllib errors are OSErrors
            _log("update check failed: %s" % error)
            failed = True
        GLib.idle_add(self._done, release, failed)

    def _done(self, release, failed):
        self.checking = False
        self.last_check = time.time()
        if release is not None:
            self.ready = release
            self._set_state(updates.AVAILABLE)
            self.on_ready(release)
        elif failed:
            # A release downloaded earlier can still be installed.
            self._set_state(updates.AVAILABLE if self.ready else updates.FAILED)
        else:
            self.ready = None
            self._set_state(updates.UP_TO_DATE)
        return False

    def _set_state(self, state):
        self.state = state
        for listener in list(self.listeners):
            listener()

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
            raise DownloadError("update %s: SHA-256 mismatch, discarded" % release.name)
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
            self._set_state(updates.NOT_CHECKED)
            return False
        log_path = os.path.join(self.folder, "install.log")
        with open(log_path, "wb") as log:
            subprocess.Popen(["sh", path], stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT,
                             start_new_session=True, cwd=self.folder)  # nosec B603 B607 - our verified installer
        return True
