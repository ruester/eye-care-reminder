using System;
using System.Threading;
using System.Windows.Forms;

namespace EyeCareReminder
{
    internal static class Program
    {
        private const string MutexName = @"Local\EyeCareReminder";
        private const string ShowSettingsEventName = @"Local\EyeCareReminder.ShowSettings";

        /// <summary>Passed by the logon autostart entry: start silently in the tray.</summary>
        private const string AutostartArgument = "--autostart";

        /// <summary>
        /// Started by the user (Start menu, installer) rather than at logon: open the
        /// settings so the user sees that the app is running.
        /// </summary>
        internal static bool ShouldOpenSettings(string[] args) => Array.IndexOf(args, AutostartArgument) < 0;

        [STAThread]
        private static void Main(string[] args)
        {
            using (var mutex = new Mutex(true, MutexName, out bool isFirstInstance))
            {
                if (!isFirstInstance)
                {
                    // Already running in the tray: ask that instance to open its settings.
                    try
                    {
                        using (var showSettings = EventWaitHandle.OpenExisting(ShowSettingsEventName))
                        {
                            showSettings.Set();
                        }
                    }
                    catch (WaitHandleCannotBeOpenedException)
                    {
                    }
                    return;
                }

                // Errors are logged (Log.FilePath) and the app keeps running in the tray.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log.Write("Unhandled error: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("Fatal error: " + e.ExceptionObject);
                Log.Write($"Started {AppVersion.Display(AppVersion.Current)}");

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName))
                {
                    Application.Run(new TrayApplicationContext(showSettings, ShouldOpenSettings(args)));
                }
            }
        }
    }
}
