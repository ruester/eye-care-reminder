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
