using System;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EyeCareReminder
{
    /// <summary>
    /// Runs the application from the notification area (system tray) and shows
    /// an eye break notification every configured interval.
    /// </summary>
    internal sealed class TrayApplicationContext : ApplicationContext
    {
        private readonly NotifyIcon trayIcon;
        private readonly System.Windows.Forms.Timer reminderTimer;
        private readonly RegisteredWaitHandle showSettingsRegistration;
        private int intervalMinutes;
        private bool autoHide;
        private int autoHideSeconds;
        private Language language;
        private string monitor;
        private Corner corner;
        private readonly ToolStripMenuItem settingsItem;
        private readonly ToolStripMenuItem breakNowItem;
        private readonly ToolStripMenuItem exitItem;
        private readonly ToolStripMenuItem updateItem;
        private readonly Updater updater;
        private SettingsForm settingsForm;
        private NotificationPopup popup;

        public TrayApplicationContext(WaitHandle showSettingsSignal, bool openSettings)
        {
            bool isFirstRun = !Settings.Exists();
            intervalMinutes = Settings.LoadIntervalMinutes();
            autoHide = Settings.LoadAutoHide();
            autoHideSeconds = Settings.LoadAutoHideSeconds();
            language = Languages.FromSetting(Settings.LoadLanguage());
            monitor = Settings.LoadMonitor();
            corner = Settings.LoadCorner();
            if (isFirstRun)
            {
                Settings.SaveIntervalMinutes(intervalMinutes);
                Settings.SaveAutoHide(autoHide, autoHideSeconds);
            }
            MigrateMonitor();

            var menu = new ContextMenuStrip();
            settingsItem = new ToolStripMenuItem(null, null, (s, e) => ShowSettings());
            settingsItem.Font = new System.Drawing.Font(settingsItem.Font, System.Drawing.FontStyle.Bold);
            breakNowItem = new ToolStripMenuItem(null, null, (s, e) => ShowReminder());
            exitItem = new ToolStripMenuItem(null, null, (s, e) => ExitThread());
            updateItem = new ToolStripMenuItem(null, null, (s, e) => InstallUpdate()) { Visible = false };
            menu.Items.Add(settingsItem);
            menu.Items.Add(breakNowItem);
            menu.Items.Add(updateItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);
            ApplyMenuTexts();

            trayIcon = new NotifyIcon
            {
                Icon = AppIcon.Load(SystemInformation.SmallIconSize),
                ContextMenuStrip = menu,
                Visible = true,
            };
            trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    ShowSettings();
                }
            };

            reminderTimer = new System.Windows.Forms.Timer();
            reminderTimer.Tick += (s, e) => ShowReminder();
            RestartTimer();

            // A second instance (e.g. started from the Start menu) asks us to open the settings.
            var uiContext = new WindowsFormsSynchronizationContext();
            showSettingsRegistration = ThreadPool.RegisterWaitForSingleObject(
                showSettingsSignal, (state, timedOut) => uiContext.Post(_ => ShowSettings(), null),
                null, Timeout.Infinite, false);

            updater = new Updater(AppVersion.Current);
            updater.UpdateReady += OnUpdateReady;
            // E.g. a check found nothing newer, or the downloaded file vanished.
            updater.StateChanged += () =>
            {
                updateItem.Visible = updater.Ready != null;
                ApplyMenuTexts();
            };
            updater.Start();

            // Locking the screen counts as a break: restart the interval on unlock.
            SystemEvents.SessionSwitch += OnSessionSwitch;

            if (isFirstRun)
            {
                var texts = language.Texts;
                ShowPopup(texts.RunningTitle,
                    string.Format(texts.RunningMessage, TimeFormat.Time(DateTime.Now.AddMinutes(intervalMinutes))),
                    autoHide ? autoHideSeconds : 0);
            }

            if (openSettings)
            {
                uiContext.Post(_ => ShowSettings(), null);
            }
        }

        /// <summary>
        /// Replaces a stored device name of versions up to 1.5 by the monitor's id once that
        /// monitor is connected (see <see cref="Monitors"/>).
        /// </summary>
        private void MigrateMonitor()
        {
            if (string.IsNullOrEmpty(monitor))
            {
                return;
            }
            string migrated = Monitors.Migrate(Monitors.Connected(), monitor);
            if (migrated != monitor)
            {
                Log.Write($"Monitor setting \"{monitor}\" replaced by \"{migrated}\"");
                monitor = migrated;
                Settings.SaveMonitor(monitor);
            }
        }

        private void ShowReminder()
        {
            MigrateMonitor();
            ShowBreakNotification();
            RestartTimer();
        }

        private void ShowBreakNotification() =>
            ShowBreakNotification(autoHide ? autoHideSeconds : 0, language.Texts, monitor, corner);

        private void ShowBreakNotification(int hideAfterSeconds, Texts texts, string onMonitor, Corner inCorner)
        {
            ShowPopup(texts.BreakTitle, texts.BreakMessage, hideAfterSeconds, onMonitor, inCorner);
        }

        /// <param name="hideAfterSeconds">0 keeps the popup open until it is clicked.</param>
        /// <param name="onMonitor">Monitor id (see <see cref="Monitors"/>); null = the saved one.</param>
        /// <param name="inCorner">Corner of the monitor; null = the saved one.</param>
        /// <param name="onClick">Runs when the popup is clicked (not its ✕).</param>
        private void ShowPopup(string title, string message, int hideAfterSeconds, string onMonitor = null, Corner? inCorner = null,
            Action onClick = null)
        {
            popup?.Close();
            popup = new NotificationPopup(title, message, hideAfterSeconds * 1000, onMonitor ?? monitor, inCorner ?? corner, onClick);
            popup.FormClosed += (s, e) =>
            {
                if (s == popup)
                {
                    popup = null;
                }
                ((Form)s).Dispose();
            };
            popup.Show();
        }

        /// <summary>The open settings dialog, or null (tests).</summary>
        internal SettingsForm OpenSettingsForm => settingsForm;

        /// <summary>The open notification popup, or null (tests).</summary>
        internal NotificationPopup OpenPopup => popup;

        internal void ShowSettings()
        {
            if (settingsForm != null)
            {
                settingsForm.Activate();
                return;
            }

            using (settingsForm = new SettingsForm(intervalMinutes, autoHide, autoHideSeconds, language, monitor,
                Monitors.Connected(), corner, ShowBreakNotification, updater, InstallUpdate))
            {
                // Never owned: ShowDialog() makes the active window the owner, which can be an open
                // notification popup, and closing that popup would destroy the dialog with it.
                if (settingsForm.ShowDialog(NoOwner.Instance) == DialogResult.OK)
                {
                    intervalMinutes = settingsForm.IntervalMinutes;
                    autoHide = settingsForm.AutoHide;
                    autoHideSeconds = settingsForm.AutoHideSeconds;
                    language = settingsForm.SelectedLanguage;
                    monitor = settingsForm.Monitor;
                    corner = settingsForm.Corner;
                    Settings.SaveIntervalMinutes(intervalMinutes);
                    Settings.SaveAutoHide(autoHide, autoHideSeconds);
                    Settings.SaveLanguage(language.Code);
                    Settings.SaveMonitor(monitor);
                    Log.Write($"Monitor setting saved: \"{monitor}\"");
                    Settings.SaveCorner(corner);
                    ApplyMenuTexts();
                    RestartTimer();
                }
            }
            settingsForm = null;
        }

        /// <summary>
        /// A newer release is downloaded: offers it in the tray menu and, unless a reminder is
        /// showing, with a popup for 10 seconds (a click on it installs the update).
        /// </summary>
        private void OnUpdateReady(ReleaseAsset release)
        {
            updateItem.Visible = true;
            ApplyMenuTexts();
            if (popup == null && settingsForm == null)
            {
                var texts = language.Texts;
                ShowPopup(texts.UpdateTitle, string.Format(texts.UpdateMessage, VersionText(release.Version)),
                    UpdatePopupSeconds, onClick: InstallUpdate);
            }
        }

        private void InstallUpdate()
        {
            if (!updater.Install())
            {
                updateItem.Visible = false;
                updater.Check(); // download it again
            }
        }

        private const int UpdatePopupSeconds = 10;

        /// <summary>"1.6.0".</summary>
        private static string VersionText(Version version) => AppVersion.Display(version).Substring(1);

        /// <summary>An owner with no window: the dialog gets no owner at all.</summary>
        private sealed class NoOwner : IWin32Window
        {
            public static readonly NoOwner Instance = new NoOwner();

            public IntPtr Handle => IntPtr.Zero;
        }

        private void RestartTimer()
        {
            reminderTimer.Stop();
            reminderTimer.Interval = intervalMinutes * 60 * 1000;
            reminderTimer.Start();

            trayIcon.Text = TimeFormat.TrayText(DateTime.Now.AddMinutes(intervalMinutes), language.Texts);
        }

        private void ApplyMenuTexts()
        {
            var texts = language.Texts;
            settingsItem.Text = texts.MenuSettings;
            breakNowItem.Text = texts.MenuBreakNow;
            exitItem.Text = texts.MenuExit;
            if (updater?.Ready != null)
            {
                updateItem.Text = string.Format(texts.MenuInstallUpdate, VersionText(updater.Ready.Version));
            }
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionUnlock)
            {
                RestartTimer();
            }
        }

        protected override void ExitThreadCore()
        {
            settingsForm?.Close();
            popup?.Close();
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            showSettingsRegistration.Unregister(null);
            updater.Dispose();
            reminderTimer.Dispose();
            var icon = trayIcon.Icon; // NotifyIcon neither disposes it nor keeps it after Dispose
            trayIcon.Visible = false;
            trayIcon.Dispose();
            icon?.Dispose();
            base.ExitThreadCore();
        }
    }
}
