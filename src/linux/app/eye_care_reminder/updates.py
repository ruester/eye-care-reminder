"""Release lookup for the updater (GTK-free, unit tested; same rules as Updates.cs on Windows):
the latest GitHub release, its version from the tag ("v1.6.0") and this platform's installer."""

import json
import re
from collections import namedtuple

LATEST_RELEASE_URL = "https://api.github.com/repos/ruester/eye-care-reminder/releases/latest"

# version: (major, minor, patch); name: file name; sha256: lowercase hex from GitHub's digest, or None.
Release = namedtuple("Release", "version name url sha256")

_TAG = re.compile(r"v(\d{1,9})\.(\d{1,9})\.(\d{1,9})")
_SHA256 = re.compile(r"sha256:([0-9a-fA-F]{64})")


def linux_asset_name(version):
    return "eye-care-reminder-%d.%d.%d-linux.bin" % version


def parse_tag(tag):
    """"v1.6.0" -> (1, 6, 0); None unless it is "v" + major.minor.patch."""
    match = _TAG.fullmatch(tag) if isinstance(tag, str) else None
    return tuple(int(part) for part in match.groups()) if match else None


def parse_version(text):
    """"1.5.1" (VERSION file) -> (1, 5, 1); None if invalid."""
    return parse_tag("v" + text.strip()) if isinstance(text, str) else None


def is_newer(current, latest):
    return latest is not None and current is not None and latest > current


def is_development_build(current):
    """CI and local builds are 0.0.x: they never update themselves."""
    return current is None or current[:2] == (0, 0)


def parse(text, asset_name):
    """The installer of the release in a GitHub "latest release" response, or None (no valid tag,
    a draft or prerelease, or no asset named asset_name(version))."""
    try:
        release = json.loads(text)
    except ValueError:
        return None
    if not isinstance(release, dict) or release.get("draft") is True or release.get("prerelease") is True:
        return None
    version = parse_tag(release.get("tag_name"))
    assets = release.get("assets")
    if version is None or not isinstance(assets, list):
        return None
    name = asset_name(version)
    for asset in assets:
        if not isinstance(asset, dict) or asset.get("name") != name:
            continue
        url = asset.get("browser_download_url")
        if isinstance(url, str) and url.startswith("https://"):
            digest = asset.get("digest")
            match = _SHA256.fullmatch(digest) if isinstance(digest, str) else None
            return Release(version, name, url, match.group(1).lower() if match else None)
    return None


# What the update section of the settings dialog shows (UpdateState on Windows).
DISABLED = "disabled"  # development build: section hidden
BY_ADMINISTRATOR = "by-administrator"  # root install in /opt: the app can't update it
NOT_CHECKED = "not-checked"
CHECKING = "checking"
UP_TO_DATE = "up-to-date"
AVAILABLE = "available"  # a newer release is downloaded and verified
FAILED = "failed"

STALE_AFTER_SECONDS = 60 * 60


def status_text(state, available, texts):
    """The text of the update section; None if it is hidden. available: the downloaded
    version (state AVAILABLE), e.g. (1, 6, 2)."""
    if state == BY_ADMINISTRATOR:
        return texts.update_by_administrator
    if state in (NOT_CHECKED, CHECKING):
        return texts.update_checking
    if state == UP_TO_DATE:
        return texts.update_up_to_date
    if state == AVAILABLE and available:
        return texts.update_available.format("%d.%d.%d" % available)
    if state == FAILED:
        return texts.update_check_failed
    return None


def is_stale(last_check, now, max_age=STALE_AFTER_SECONDS):
    """Whether opening the settings should check now: never checked, the last check is
    max_age seconds old, or the clock went back."""
    return last_check is None or now - last_check >= max_age or now < last_check
