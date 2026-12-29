# CLAUDE.md

Guidance for Claude Code when working in this repository.

## Project

Eye Care Reminder is a desktop notification app for **Windows** and **Linux**
that periodically (user-defined interval) reminds the user to rest their eyes.

## Workflow

Work directly on `main`: commit and push there. Do not create feature branches.

## Language of English texts

Use **US English** everywhere: app and installer texts, website, README, docs, code
comments and commit messages (color, center, gray, canceled, meters, license, ...).

## License

MIT (`LICENSE`, copyright holder Matthias Rüster). The README and the website
footer link to it. Both installers ship it (MSI: `LICENSE.txt` in the install folder,
copied into the payload by `build-windows`; Linux: `LICENSE` in the app directory). The
apps contain no third-party code, so they need no license notices in their UI; the MSI
contains parts of WiX (MS-RL: setup wizard dialogs, util custom action DLL).

## Repository layout

```
src/
  linux/
    app/           Python 3 + GTK 3 tray app (eye-care-reminder.py + eye_care_reminder/ package, icons/)
    installer/     header.sh (self-extracting stub), install.sh (install/upgrade/uninstall),
                   eye-care-reminder.desktop.in (menu + autostart entry)
    tests/         unittest tests (test_*.py) and test-installer.sh (end-to-end, CI)
  windows/
    app/           C# WinForms tray app (.NET Framework 4.8, EyeCareReminder.csproj)
    installer/     Package.wxs (WiX Toolset v5 source for the MSI), l10n/*.wxl (installer texts),
                   Build-Msi.ps1 (multilingual MSI build), Test-Installer.ps1
    tests/         xunit unit tests for the app's helpers (EyeCareReminder.Tests.csproj)
site/              landing page (static HTML/CSS/JS, i18n.js translations), deployed to GitHub Pages
build/             build output; created by the just recipes, not tracked
justfile           all build recipes
.github/workflows/build.yml   CI + GitHub release publishing + download link update
.github/workflows/pages.yml   website deployment (GitHub Pages)
.github/workflows/security.yml  weekly security scan (issues with label "security")
.github/dependabot.yml        Dependabot version updates (actions, NuGet test packages)
.github/badges/               coverage badges, committed by CI
.github/scripts/              publish-coverage-badge.sh (build.yml), security_issues.py and
                              osv_tools.py (security.yml) with their unit tests (test_*.py)
```

## Building

All builds go through `just` (`just --list` shows the recipes):

- `just build-linux` -> `build/eye-care-reminder-<version>-linux.bin` (Linux/macOS host)
- `just build-windows` -> `build/eye-care-reminder-<version>-windows-x64.msi` (Windows host
  with the .NET SDK and `pwsh`; install WiX once with
  `dotnet tool install --global wix --version 5.0.2` and
  `wix extension add --global WixToolset.Util.wixext/5.0.2` and
  `wix extension add --global WixToolset.UI.wixext/5.0.2`)
- `just test-windows` -> runs the Windows unit tests with line coverage
  (Cobertura report in `build/test-results`, Windows host with the .NET SDK)
- `just test-linux` -> runs the Linux unit tests, with line coverage if coverage.py
  is installed (`build/linux-test-results`; `PYTHON=` picks the interpreter)
- `just clean` -> deletes `build/`

The version comes from the `VERSION` environment variable (default `0.0.0`).
It must be numeric `major.minor.patch` because MSI versions do not allow
suffixes such as `-rc1`.

## Linux app

- Supported desktops: **Xfce**, **Ubuntu Unity**, **GNOME**, **KDE Plasma**, **i3**. The
  same app is installed on every desktop; there is no per-desktop variant (`desktop.py`
  detects the desktop at runtime). Python 3.8+ with PyGObject (GTK 3) and pycairo only, no
  pip packages (Debian/Ubuntu: `python3-gi python3-gi-cairo gir1.2-gtk-3.0`), plus
  AyatanaAppIndicator3/AppIndicator3 on Unity/GNOME/KDE (`gir1.2-ayatanaappindicator3-0.1`)
  and on GNOME the shell extension "AppIndicator and KStatusNotifierItem Support"
  (`gnome-shell-extension-appindicator`, built into Ubuntu).
- It mirrors the Windows app (same features, texts, languages, settings ranges):
  - `eye_care_reminder/` modules without GTK (unit tested): `plural`, `translations`
    (same texts as `Translations.cs`; a test compares them, so change both), `languages`
    (list as in `Language.cs`; detection from `LC_ALL`/`LC_MESSAGES`/`LANG`/`LANGUAGE`),
    `flags` + `painting` (cairo: flags,
    app icon; `python3 -m eye_care_reminder.painting DIR` re-renders `icons/*.png`),
    `settings` (`$XDG_CONFIG_HOME/eye-care-reminder/settings.ini`, keys
    `interval_minutes`, `auto_hide`, `auto_hide_seconds`, `language`, `monitor`, `corner`), `corners`
    (popup corner: codes `top-left`/`top-right`/`bottom-left`/`bottom-right`, default and
    unknown = bottom right; dialog order; position in a work area), `monitors`
    (monitor choice: id from the EDID, see `edid`, else GDK's manufacturer + model, ` #<n>`
    appended if empty or shared; "" = primary; drop-down entries and preselection; the
    manufacturer + model ids of versions up to 1.5 still match and are migrated), `edid`
    (monitor id from an EDID: PNP vendor + product code + `-serial`, e.g. `DEL4123-7Y2KX13`;
    same rules and test cases as `Edid.cs`), `timeformat`,
    `countdown`, `main` (`--version`), `desktop` (detection from `XDG_CURRENT_DESKTOP`,
    i3 also via `I3SOCK` without `SWAYSOCK`; Budgie/Flashback/Pantheon aren't GNOME Shell;
    tray kind; i3 work area from `i3-msg -t get_workspaces`, since i3 has no
    `_NET_WORKAREA`), `fallback` (fallback commands and notification daemons to start),
    `updates` (GitHub release JSON: tag, `.bin` asset, SHA-256 from the asset's `digest`;
    update states and the status text of the settings dialog's update section).
  - `updater` (see "Automatic updates"; only for installs the user can write to, i.e. not
    root installs in `/opt`): downloads the `.bin` to `$XDG_CACHE_HOME/eye-care-reminder/updates`,
    shows the update popup and a tray menu entry, runs it with `sh` (log `install.log` there).
  - `x11_edid` (ctypes, libX11/libXrandr: the RandR `EDID` property of each connected output;
    GTK 3 on X11 only reports the vendor code and the output name, which is GDK's model there).
  - GTK modules: `app` (Gtk.Application `io.github.ruester.EyeCareReminder`: single
    instance per session, a second start opens the settings unless `--autostart`; a
    wall-clock check every 5 s shows the reminder, so suspend doesn't delay it),
    `ui_tray` (Gtk.StatusIcon on Xfce and i3: left click = settings, tooltip = next break;
    AppIndicator elsewhere if installed, icon by name with the app's `icons/` as theme
    path (SVG); next break as a menu entry; warns on stderr on GNOME without a
    StatusNotifierWatcher), `ui_popup` (own popup on X11 like Windows:
    override-redirect window in the chosen corner (bottom right by default) of the chosen monitor's work area (primary if
    unset or not connected; on i3 above i3bar), countdown
    bar, no focus, ignores Do Not Disturb, needs no window manager. If not possible (pure
    Wayland) or failing, `FallbackReminder` tries in order: notification daemon over
    D-Bus (if running or activatable), starting an installed mako (Wayland) / dunst,
    `notify-send`, `kdialog --passivepopup`, an ordinary app window (`managed=True`),
    `xmessage`; a command counts as shown if it exits 0 or still runs after 3 s; each
    failure is logged to stderr), `ui_settings` (dialog with flag language switcher, monitor
    choice, corner choice, the update section and the installed version, `main.display_version` of the `VERSION` file, small at the bottom left),
    `session_lock` (unlock / screen saver end restarts the interval:
    org.freedesktop/xfce/gnome/cinnamon/mate ScreenSaver `ActiveChanged`, Unity's
    `com.canonical.Unity.Session` `Unlocked`, logind `Unlock` and `LockedHint`).
  - Under Wayland the app runs through XWayland (`GDK_BACKEND=x11`) if available.
- Installer (`.bin`): POSIX `sh` header with a gzipped tarball (`installer/`, `app/`,
  `VERSION`) after the `__PAYLOAD_BELOW__` marker. Keep `header.sh` and `install.sh`
  POSIX `sh` (no bashisms; Debian's `dash`), checked with shellcheck in CI. `install.sh`:
  - as a user: `~/.local/share/eye-care-reminder`, launcher `~/.local/bin/eye-care-reminder`
    (runs the app with the python3 that has GTK, preferring `/usr/bin/python3`), menu entry
    in `~/.local/share/applications`, icons in `~/.local/share/icons/hicolor`, autostart
    in `~/.config/autostart` (`--autostart`); as root: `/opt`, `/usr/local/...`,
    `/etc/xdg/autostart`;
  - compatibility check first (`check_system`, also `--check` alone): Linux, desktop
    (`detect_desktop`: Xfce, Unity, GNOME, KDE Plasma, i3 ok; other desktops: note +
    confirmation on a terminal), display server, Python >= 3.8 and the modules
    gi/gtk/cairo (one probe script; AppIndicator required on Unity/GNOME/KDE, optional
    elsewhere; GNOME: the AppIndicator extension is a dependency, enabled after the
    install with `gnome-extensions enable`; i3: reports whether the i3 config runs `dex`). Incompatible (not Linux, old Python): abort. Missing
    dependencies: lists them, prints the package manager command (apt/dnf/zypper/pacman,
    only the missing packages) and offers to run it (asks on `/dev/tty`; without a
    terminal it aborts). `EYE_CARE_REMINDER_PYTHON` overrides the interpreter (tests);
    `header.sh` checks awk/tail/tar/gzip/mktemp before extracting;
  - upgrade: stops running instances, replaces the files, restarts the app silently if it
    was running; a fresh install starts it with the settings dialog (not as root,
    not with `--no-launch`);
  - i3 without `dex` in the user's i3 config: appends a marker comment and
    `exec --no-startup-id "<launcher>" --autostart` (once); uninstall removes both lines;
    root installs / system configs only print the line;
  - uninstall: `<app dir>/uninstall.sh` (a copy of install.sh) or `--uninstall`; keeps
    the settings file.
- CI runs `src/linux/tests/test-installer.sh` under `xvfb-run dbus-run-session`: checks
  `--check` and the rejection of fake old / incomplete Pythons, the desktop rules (Unity,
  KDE, GNOME extension, Budgie, i3 via `I3SOCK`), installs a
  0.0.0 build, checks files, running app and settings window (xdotool), single instance,
  upgrades while running (settings kept, restarted), uninstalls while running (no
  leftovers), the i3 config autostart line (added once, removed on uninstall, not with
  dex), and installs/uninstalls as root.

## Windows app

- `src/windows/app` is a WinForms app without a main window, targeting
  **.NET Framework 4.8** (preinstalled on Windows 10 1903+ / 11, so the MSI
  needs no runtime). Keep it dependency-free (no NuGet packages).
- `TrayApplicationContext` owns the tray icon (left click or "Settings..."
  opens `SettingsForm`, which also has a "Test notification" button and shows the installed
  version small at the bottom left, `AppVersion`: "v1.3.3" from the assembly version; menu also
  has "Take a break now", "Update to version X" (only once an update is downloaded) and "Exit") and a
  timer that shows a notification every interval. Unlocking the session
  restarts the interval.
- Notifications are drawn by the app itself (`NotificationPopup`: borderless,
  topmost, non-activating window in the chosen corner (bottom right by default) of the work
  area of the chosen monitor (primary if unset or not connected), closes on click; with auto-hide enabled it also closes
  after the configured time and a countdown bar at the bottom shrinks from
  right to left until it closes). Do not switch back to
  `NotifyIcon.ShowBalloonTip`: Windows 10/11 silently drops those when Do Not
  Disturb / Focus Assist is on or app notifications are disabled.
- The settings dialog is shown with `ShowDialog(NoOwner.Instance)`: plain `ShowDialog()` makes
  the active window its owner, which can be an open notification popup, and closing that popup
  destroyed the dialog with it (v1.5.x bug; `SettingsDialogTests` clicks "Test notification"
  in the real dialog and checks it stays open).
- Log file `%LOCALAPPDATA%\EyeCareReminder\EyeCareReminder.log` (`Log.cs`, rotated to
  `EyeCareReminder.old.log` at 256 KB): startup, unhandled exceptions, monitor lookups (which
  monitor each popup uses, missing EDIDs), updater. Ask users for it when debugging.
- Startup: the logon autostart entry passes `--autostart` and the app starts
  silently in the tray. Any other launch (Start menu, installer's "Launch"
  checkbox) opens the settings dialog so the user sees that the app is running
  (Windows 11 hides new tray icons in the overflow by default).
- Settings (under `HKCU\Software\EyeCareReminder`, see `Settings.cs`), DWORDs
  `IntervalMinutes` (default 20 (20-20-20 rule), range 1-1440), `AutoHide` (0/1, default 1)
  and `AutoHideSeconds` (default 60, range 1-300), and the string `Language`
  (also written by the installer), and the string `Monitor` (the monitor's id, see below;
  missing or empty = primary monitor), and the string `Corner` (`top-left`,
  `top-right`, `bottom-left`, `bottom-right`, the same codes as on Linux, see `Corners.cs`;
  missing or unknown = bottom right). "Test notification" uses the auto-hide
  values, the language, the monitor and the corner currently selected in the dialog, even if unsaved.
- Monitor identity (`Monitors.cs` + `Edid.cs`, Linux `monitors.py` + `edid.py` + `x11_edid.py`):
  the id comes from the monitor's EDID: PNP vendor + product code + `-serial`
  (`DEL4123-7Y2KX13`), so a monitor that is unplugged and plugged in again, into any port,
  gets the reminder again (while unplugged it shows on the primary monitor); ` #<n>` is
  appended if several connected monitors share an id. Windows reads the EDID from
  `HKLM\SYSTEM\CurrentControlSet\Enum\DISPLAY\<hardware id>\<instance>\Device Parameters\EDID`
  (path from `EnumDisplayDevices` with `EDD_GET_DEVICE_INTERFACE_NAME`). The monitor list is
  read fresh with `EnumDisplayMonitors` + `GetMonitorInfo` each time (`Screen.AllScreens` is
  cached by WinForms and misses replugged monitors). Without an EDID the id is the hardware id
  from the device path (`DEL4123`, not `Default_Monitor`), else the device name (Windows) or GDK's manufacturer + model (Linux), which was the
  id of every monitor up to version 1.5: those stored ids still match and are replaced by
  the EDID id at startup and before each reminder once that monitor is connected.
  Matching (`Monitors.Match` / `monitors.index_of`) is tolerant, in this order: same id, same
  old id, the only monitor with the same id without ` #<n>` (identical monitors are numbered
  by order, which changes when one is unplugged), the only monitor of the same model
  (`DEL4123`) if one of the two ids lacks a serial number (the EDID couldn't be read once,
  e.g. just after plugging in). `Migrate` only replaces a stored id with a better one (old id,
  or an id gaining its serial number), never with one with less information.
- Automatic updates (`Updates.cs` + `Updater.cs`, Linux `updates.py` + `updater.py`): 1 minute
  after start and then every 12 hours the app asks
  `https://api.github.com/repos/ruester/eye-care-reminder/releases/latest` (no drafts or
  prereleases). If its tag is newer, it downloads the platform's asset (`.msi` /
  `.bin`), checks its SHA-256 against the asset's `digest` (deleted on mismatch), then shows
  a 10-second popup "Update available" (only if no reminder popup or settings dialog is open)
  and the tray menu entry "Update to version X". Clicking the popup (not its ✕) or the entry
  checks the file again and starts the installer (Windows: `msiexec /i`, UAC prompt; the MSI
  closes the app, its final page can start it again). Development builds (`0.0.x`) never update.
  The settings dialog has an "Updates" section showing the updater's state (`UpdateState` /
  `updates.*` states, text from `Updates.StatusText` / `updates.status_text`): checking, up to
  date, "Version X is available." with an "Update now" button, check failed, and on Linux root
  installs "Updates are installed by the administrator."; hidden for development builds. It
  follows state changes while open, and opening the dialog checks again if the last check is
  an hour old (`CheckIfStale` / `check_if_stale`), which also resets the 12-hour timer. Asset names must
  stay `eye-care-reminder-<version>-windows-x64.msi` / `-linux.bin`.
- Monitor choice (`Monitors.cs`, Linux `monitors.py`): with one monitor the settings dialog's
  list has only "Primary monitor"; with more it lists only the monitors, "Monitor 1",
  "Monitor 2", ... (numbered in device-name order on Windows, GDK order on Linux), nothing
  else. Preselected: the stored monitor, else (stored "" or not connected) the primary one.
  While the preselected entry is unchanged, saving keeps a stored monitor (it may be unplugged
  right now, undocked laptop); with several monitors listed, every other save stores the
  selected monitor's id, also when it is the primary one (`Monitors.ToStore` /
  `monitors.to_store`): storing "primary" made the reminder follow Windows' primary monitor,
  which can move to another monitor while the chosen one is unplugged. With one monitor the
  only entry is "Primary monitor" and the stored value is kept.

## Languages (Windows app and installer; the Linux app has the same languages and texts)

- Supported: English (`en`, no US/GB distinction, UK flag), German `de`,
  French `fr`, Italian `it`, Spanish `es`, Portuguese `pt`, Dutch `nl`,
  Norwegian Bokmål `nb`, Swedish `sv`, Finnish `fi`, Czech `cs`, Polish `pl`,
  Croatian `hr`. One entry per language, no regional variants (Belgian users pick
  Nederlands or Français). Language switchers (apps, installer, website) list language
  names in the language itself, alphabetically, with flags ("Čeština", "Deutsch",
  "English", "Español", "Français", ...), never country names. The Belgian variants
  `nl-BE`/`fr-BE` existed up to version 1.3: a stored code with a region is read as its
  language (`FromSetting`/`from_setting`, installer `SetAppLanguageFormer*`).
- App: `Language.cs` (`Languages.All`, detection, codes), `Translations.cs` (all
  texts, `Texts.cs` describes them), `Plural.cs` (one/few/other forms for
  cs/pl/hr), `Flag.cs` + `FlagPainter.cs` (flags drawn with GDI+: Windows has no
  flag emoji), `LanguageComboBox.cs` (owner-drawn switcher in the settings dialog,
  which re-translates itself on change). Language: stored `Language` value if
  valid, else the Windows display language (`CurrentUICulture`, any region;
  nn/no -> nb), else English.
- Adding a text: add a property to `Texts` and a value in every language of
  `Translations` (the unit tests check completeness, placeholders and `&`
  accelerators). Adding a language: `Translations`, `Languages.All`, `Flags`,
  the installer's `ComboBox` list in `Package.wxs`, and (for installer texts) a
  culture in `Build-Msi.ps1` plus `l10n/<culture>.wxl`.
- Installer: `Build-Msi.ps1` builds `Package.wxs` once per culture (13 cultures,
  `l10n/<culture>.wxl` + the WixUI translations), derives a code-page-neutral base
  (code page 0, ASCII language names) from the en-US MSI because a transform can't
  change a fixed code page, creates language transforms
  (`wix msi transform -t language`) from that base to every culture (en-US too), embeds them as
  substorages named by LCID and lists all LCIDs in the summary Template, then
  checks each transform. Windows Installer applies the transform of the Windows
  display language automatically (`TRANSFORMS=:1029` forces one). The wizard
  language itself can't be switched at runtime (MSI limitation); the extra
  `LanguageDlg` page (after Welcome) chooses the app language (`APPLANGUAGE`,
  default: the transform's language, or the previously installed value) and writes it to HKCU. Code pages: 1252, and 1250
  for cs/pl/hr, so the MSI list shows "Cestina" resp. "Espanol"/"Portugues" where
  Č/ñ/ê don't fit the code page (`NameCzech`/`NameSpanish`/`NamePortuguese` strings; the
  neutral base uses ASCII spellings, `$asciiNames` in `Build-Msi.ps1`). Check new names
  against both code pages (e.g. "Norsk", not "Norsk bokmål": cp1250 has no å).
- Single instance via a named mutex; launching the exe again signals the running
  instance (named event) to open the settings dialog.
- `NotifyIcon.Text` must stay <= 63 characters (throws otherwise on .NET Framework).
- `EyeCareReminder.ico` uses BMP frames up to 64px and a PNG frame for 256px;
  keep it that way (PNG-only frames break some icon loaders).

## Windows unit tests

- `src/windows/tests` tests the app's helpers, not the UI: `TimeFormat`
  (interval texts, tray tooltip <= 63 chars), `Countdown` (popup countdown
  bar), `Settings` (defaults, ranges, round trip), `Monitors` (monitor list entries, ids, migration,
  EDID registry path; one test runs the real lookup), `Edid`, `Corners`
  (codes, popup position), `Updates` (release JSON parsing, version comparison, status texts),
  `SettingsDialog` (the real dialog and popup on the CI desktop, the update section with a fake
  check) and
  `Program.ShouldOpenSettings`. Put new logic into such UI-free helpers so it
  can be tested; the app exposes internals via `InternalsVisibleTo`.
- The test project may use NuGet packages (xunit, Microsoft.NET.Test.Sdk);
  the app itself stays dependency-free.
- `SettingsTests` sets `Settings.KeyPath` to a throwaway key below
  `HKCU\Software\EyeCareReminder.Tests` and deletes it afterwards.
- Coverage uses Microsoft Code Coverage (`coverage.runsettings`, limited to
  `EyeCareReminder.exe`), so it is measured over the whole app including UI code.
  Tests run in Debug because Release builds have no PDBs.
- Coverage badges: on pushes to `main` the CI Windows and Linux jobs render
  `.github/badges/{windows,linux}-coverage.svg` (shields.io, via
  `.github/scripts/publish-coverage-badge.sh`) and commit them to `main`
  ("Update Windows coverage badge to N%") when they changed; the README shows them via
  relative paths. Don't edit them by hand. Linux coverage is measured over the whole
  `src/linux/app` (GTK modules included, they are only tested end-to-end).

## Windows installer notes

- Upgrades keep the install folder of the installed version: `PREVIOUSINSTALLFOLDER`
  (from 1.4.1 on the value `InstallFolder` in `HKLM\SOFTWARE\EyeCareReminder`; for earlier
  versions a `ComponentSearch` for the exe's component, whose GUID is written out in
  `Package.wxs` and must never change) sets `INSTALLFOLDER` (UI and silent installs); the wizard then
  skips `InstallDirDlg` and `LanguageDlg` shows the folder (`UpgradeFolderLabel`).
- The MSI installs to `Program Files\Eye Care Reminder`, adds a Start menu
  shortcut, registers autostart for all users
  (`HKLM\...\CurrentVersion\Run`).
- Running app on install/upgrade/uninstall: the deferred `CloseTrayApp` action
  (`WixQuietExec` + `taskkill /F`, LocalSystem) ends every instance right after
  `InstallInitialize`, before files are touched. `MajorUpgrade` uses
  `Schedule="afterInstallExecute"` (new files first, old product removed last):
  `RemoveExistingProducts` may not follow script-generating actions such as
  `CloseTrayApp` when scheduled early (error 2613). `MSIRESTARTMANAGERCONTROL=Disable`
  avoids the "files in use" prompt.
- CI tests this with `src/windows/installer/Test-Installer.ps1`: installs a
  0.0.0 build into a custom folder with the Czech transform (`TRANSFORMS=:1029`, checks app
  language `cs`; the uninstall entry always shows the base language 1033), starts the app, upgrades to the current build (language and folder must be
  kept) and uninstalls, each while the app is running (no reboot, no leftovers,
  one product entry).
  Non-tag CI builds are versioned `0.0.<run number>` so the upgrade is real.
- Setup wizard: `WixUI_InstallDir` plus `LanguageDlg`, with the license page skipped (no license
  yet; drop the two `Order="99"` overrides once a `WixUILicenseRtf` exists).
  The final page has a "Launch Eye Care Reminder" checkbox (`WixShellExec`,
  runs as the non-elevated user). Silent installs (`/qn`) don't launch the app;
  it starts at the next logon.

- The MSI is built with the WiX Toolset and is **not code-signed** (planned for later).
  This is valid: the MSI installs normally, but Windows SmartScreen shows
  "Windows protected your PC" for downloaded files (users click "More info" ->
  "Run anyway") and the UAC prompt says "Unknown publisher". Researched options:
  - SignPath Foundation: free for open-source projects (public repo, OSI license, CI
    builds); the publisher shown is "SignPath Foundation". Best fit for this repo.
  - Azure Artifact Signing (formerly Trusted Signing, from $9.99/month): organizations in
    the EU and elsewhere; individuals only in the USA/Canada.
  - OV certificate from a CA (about $150-300/year), key in hardware or the CA's cloud
    signing service (required since 2023).
  - Microsoft Store: doesn't sign MSI/EXE installers (only MSIX, which would mean
    repackaging the app).
  No option removes the SmartScreen warning at once: reputation builds per file with
  downloads (EV certificates no longer skip that since 2024); the UAC prompt stays
  (per-machine install), only with the publisher name. Implementation: sign
  `EyeCareReminder.exe` before packaging and the MSI as the very last step, after
  `Build-Msi.ps1` has embedded the transforms (`signtool sign /fd sha256 /tr <timestamp
  server> /td sha256`).
- Keep `UpgradeCode` in `Package.wxs` unchanged forever; it links versions for
  major upgrades.

## Website

- `site/` is a static landing page (no build step, no framework):
  `index.html`, `style.css`, `logo.svg` (vector copy of the app
  icon) and PNG icons. Its colors match the Windows app (`#00897B` accent,
  `#26A69A`, `#D6ECE9` countdown track, `#142128`); it supports dark mode.
- Languages: English (in the HTML itself), Spanish, French, Italian and German
  in `i18n.js` (elements with `data-i18n` keys; `{version}` = `<html data-version>`).
  Selection: `?lang=xx`, else the choice remembered in localStorage, else the
  browser language. Translate new texts in all four languages there.
- The download buttons link directly to the `.msi` / `.bin` of `release_version`
  (updated by CI after each release, see Releases); the Linux card shows the
  `chmod +x` / run commands with the versioned file name (also updated by `bump-version`).
- The repository is public. `.github/workflows/pages.yml` deploys `site/` to
  https://ruester.github.io/eye-care-reminder/ (Pages source: GitHub Actions) on pushes
  to `main` that touch it and on manual runs. Its deploy job is skipped if the repository
  is ever private again (Pages needs a paid plan for private repos).
- `build.yml` ignores changes that only touch the site.

## Security

- `.github/workflows/security.yml` runs every Friday 05:00 UTC (06:00 German winter time;
  cron is UTC only) and on demand (Actions -> Security scan -> Run workflow). Jobs, each
  writing SARIF:
  - `secrets`: gitleaks over the whole git history (`--redact`);
  - `dependencies`: OSV-Scanner over the lock files (the Windows test project has
    `packages.lock.json`, `RestorePackagesWithLockFile`), and `osv_tools.py`, which reads
    the WiX tool/extension versions from `build.yml` and asks the OSV API (no lock file
    knows them; a test fails if the install lines change so the regexes no longer match);
  - `workflows`: zizmor over `.github/workflows`;
  - `code`: Bandit (Linux app + CI scripts, medium/high severity) and Semgrep registry
    rule sets (security-audit, secrets, csharp, javascript; shell scripts: shellcheck in build.yml).
  Exit codes for "findings found" are accepted; anything else fails the job (the report
  still runs and then fails the workflow).
- `report` job: `security_issues.py` creates one issue per (tool, rule, file) with label
  `security` and a hidden fingerprint marker. Triage via the issue state: open = known;
  closed as *not planned* = dismissed (never reported again); closed as *completed* =
  fixed (reopened if found again). Open issues are closed automatically when their
  finding disappears (only for tools that ran). Suppress a false positive in the code
  instead where the tool supports it (`# nosec BXXX` with the reason on the line above,
  `# zizmor: ignore[rule]`, `// nosemgrep`).
- Scanner versions are pinned in the workflow's `env` (binaries with SHA-256 checks);
  update them there. All actions are pinned to commit hashes with the version in a comment
  (`uses: owner/action@<sha> # vX.Y.Z`); keep it that way for new actions, and keep
  `persist-credentials: false` on checkouts unless a later step needs the git credentials.
- Dependabot (`.github/dependabot.yml`): weekly grouped pull requests for the actions and
  the NuGet test packages (Fridays 06:00 Europe/Berlin). Dependabot alerts and security
  updates must be enabled in the repository settings (Advanced Security).
- Not covered: the Linux app's runtime dependencies are distribution packages (Python,
  PyGObject, GTK), updated by the user's distribution; the Windows app has no packages.

## Releases

`.github/workflows/build.yml` runs the Windows and Linux unit tests, builds both installers and tests them on every push to any branch and on PRs. Pushing a
tag `vX.Y.Z` additionally creates a GitHub release with both installers
attached. Asset names contain the version
(`eye-care-reminder-<version>-linux.bin`, `eye-care-reminder-<version>-windows-x64.msi`)
so repeated downloads don't overwrite each other.

`release_version` in the justfile is the latest published release. The README
and `site/index.html` link directly to that release's installers
(`releases/download/vX.Y.Z/...`) and show its version. Don't edit these by
hand: after publishing a tag's release, the `update-download-links` job in
`build.yml` runs `just bump-version X.Y.Z` on main (never downgrades, no-op if
already current), commits "Update download links to vX.Y.Z" and starts the
website deployment (pushes with `GITHUB_TOKEN` don't
trigger workflows, a `workflow_dispatch` does). The links therefore only
switch once the new installers exist. Pull afterwards: main has that commit.

Release by tagging main with an annotated tag whose message summarizes the
release for users (always include a message when proposing tag commands). The
`release` job uses the tag message as the release notes on GitHub (first line,
blank line, further paragraphs from additional `-m` options, e.g. a `- ...` list),
followed by GitHub's generated "Full Changelog" link; it re-fetches the tag because
`actions/checkout` makes it lightweight, and warns if the tag is not annotated:

```bash
git pull && git tag -a v1.0.0 -m "Short summary of what's new" && git push origin v1.0.0
```
