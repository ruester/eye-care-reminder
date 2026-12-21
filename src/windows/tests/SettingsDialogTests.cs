using System;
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

        [Fact]
        public void TestNotificationKeepsTheDialogOpen()
        {
            string result = RunOnStaThread(() =>
            {
                using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset))
                {
                    var context = new TrayApplicationContext(signal, openSettings: false);
                    string outcome = "the dialog never opened";
                    int tick = 0;
                    var timer = new System.Windows.Forms.Timer { Interval = 500 };
                    timer.Tick += (s, e) =>
                    {
                        var dialog = context.OpenSettingsForm;
                        tick++;
                        if (tick == 1 && dialog != null)
                        {
                            dialog.ClickTestNotification();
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
                    timer.Dispose();
                    context.ExitThread();
                    return outcome;
                }
            });

            Assert.Equal("open", result);
        }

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
    }
}
