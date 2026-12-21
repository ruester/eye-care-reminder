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
