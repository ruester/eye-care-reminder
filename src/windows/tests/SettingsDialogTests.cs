using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Xunit;

namespace EyeCareReminder.Tests
{
    /// <summary>
    /// Drives the real settings dialog of the tray app (needs a desktop: CI's Windows runner has
    /// one) against a throwaway settings key.
    /// </summary>
    [Collection(SettingsKeyCollection.Name)]
    public sealed class SettingsDialogTests : IDisposable
    {
        private readonly string originalKeyPath = Settings.KeyPath;

        public SettingsDialogTests()
        {
            Settings.KeyPath = @"Software\EyeCareReminder.Tests\" + Guid.NewGuid().ToString("N");
        }

        public void Dispose()
        {
            Settings.KeyPath = originalKeyPath;
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\EyeCareReminder.Tests", false);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)] // first run: the "is running" popup is open when the dialog opens
        public void TestNotificationKeepsTheDialogOpen(bool firstRun)
        {
            if (!firstRun)
            {
                Settings.SaveIntervalMinutes(Settings.DefaultIntervalMinutes);
            }
            var events = new List<string>();
            string result = RunOnStaThread(() =>
            {
                using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset))
                {
                    var clock = Stopwatch.StartNew();
                    void Note(string text) => events.Add($"{clock.ElapsedMilliseconds,5} ms {text}");
                    var context = new TrayApplicationContext(signal, openSettings: false);
                    string outcome = "the dialog never opened";
                    int tick = 0;
                    SettingsForm watched = null;
                    var timer = new System.Windows.Forms.Timer { Interval = 500 };
                    timer.Tick += (s, e) =>
                    {
                        var dialog = context.OpenSettingsForm;
                        tick++;
                        if (tick == 1 && dialog != null)
                        {
                            watched = dialog;
                            dialog.FormClosing += (_, args) => Note($"dialog closing: {args.CloseReason}, result {dialog.DialogResult}");
                            dialog.VisibleChanged += (_, __) => Note($"dialog visible: {dialog.Visible}");
                            dialog.HandleDestroyed += (_, __) => Note("dialog handle destroyed");
                            Note($"dialog owner 0x{GetWindowLong(dialog.Handle, GWL_HWNDPARENT).ToInt64():X}, " +
                                $"active window 0x{GetActiveWindow().ToInt64():X}, popup {Describe(context.OpenPopup)}");
                            dialog.ClickTestNotification();
                            Note($"clicked; popup {Describe(context.OpenPopup)}");
                        }
                        else if (tick == 6)
                        {
                            timer.Stop();
                            outcome = dialog != null && dialog.Visible && !dialog.IsDisposed
                                ? "open" : "closed after the test notification";
                            dialog?.Close();
                        }
                    };
                    timer.Start();
                    context.ShowSettings(); // modal: returns when the dialog closes
                    Note("ShowSettings returned");
                    timer.Dispose();
                    context.ExitThread();
                    return outcome;
                }
            });

            Assert.True(result == "open", result + ":\n" + string.Join("\n", events));
        }

        [Fact]
        public void UpdateSectionShowsTheStateAndOffersADownloadedUpdate()
        {
            int installs = 0;
            var states = new List<string>();
            var release = new ReleaseAsset(new Version(9, 9, 9), "eye-care-reminder-9.9.9-windows-x64.msi", "https://example.invalid/", null);
            string result = RunOnStaThread(() =>
            {
                var found = new[] { Updater.CheckResult.UpToDate, new Updater.CheckResult(release, false) };
                int checks = 0;
                using (var updater = new Updater(new Version(1, 0, 0), () => found[Math.Min(checks++, 1)]))
                using (var form = new SettingsForm(20, true, 60, Languages.Find("de"), Monitors.Primary,
                    new MonitorInfo[0], Corner.BottomRight, (a, b, c, d) => { }, updater, () => installs++))
                {
                    string outcome = "timed out";
                    var timer = new System.Windows.Forms.Timer { Interval = 300 };
                    int tick = 0;
                    timer.Tick += (s, e) =>
                    {
                        tick++;
                        states.Add($"{updater.State}: {form.UpdateStatus} (button {form.UpdateButtonShown})");
                        if (updater.State == UpdateState.UpToDate && checks == 1)
                        {
                            updater.Check(); // the next check finds 9.9.9
                        }
                        else if (updater.State == UpdateState.Available)
                        {
                            timer.Stop();
                            outcome = form.UpdateStatus == "Version 9.9.9 ist verfügbar." && form.UpdateButtonShown
                                ? "ok" : "wrong section";
                            form.ClickUpdateNow();
                            form.Close();
                        }
                        else if (tick > 40)
                        {
                            timer.Stop();
                            form.Close();
                        }
                    };
                    timer.Start();
                    form.ShowDialog(); // opening it checks: never checked before
                    timer.Dispose();
                    return outcome;
                }
            });

            Assert.True(result == "ok", result + ":\n" + string.Join("\n", states));
            Assert.Contains(states, line => line.StartsWith("UpToDate: Ihre Version ist aktuell. (button False)"));
            Assert.Equal(1, installs);
        }

        [Fact]
        public void UpdateSectionIsHiddenForDevelopmentBuilds()
        {
            string status = RunOnStaThread(() =>
            {
                using (var updater = new Updater(new Version(0, 0, 0)))
                using (var form = new SettingsForm(20, true, 60, Languages.Find("de"), Monitors.Primary,
                    new MonitorInfo[0], Corner.BottomRight, (a, b, c, d) => { }, updater))
                {
                    string shown = "never shown";
                    form.Shown += (s, e) =>
                    {
                        shown = form.UpdateStatus ?? "hidden";
                        form.Close();
                    };
                    form.ShowDialog();
                    return shown;
                }
            });

            Assert.Equal("hidden", status);
        }

        private static string Describe(Form form) =>
            form == null ? "none" : $"0x{form.Handle.ToInt64():X} (owner 0x{GetWindowLong(form.Handle, GWL_HWNDPARENT).ToInt64():X})";

        private static T RunOnStaThread<T>(Func<T> action)
        {
            T result = default;
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    result = action();
                }
                catch (Exception exception)
                {
                    error = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            if (!thread.Join(TimeSpan.FromSeconds(60)))
            {
                throw new TimeoutException("The settings dialog test hung");
            }
            if (error != null)
            {
                throw new Exception("Settings dialog test failed", error);
            }
            return result;
        }

        private const int GWL_HWNDPARENT = -8;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();
    }
}
