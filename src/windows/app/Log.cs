using System;
using System.IO;
using System.Text;

namespace EyeCareReminder
{
    /// <summary>
    /// Diagnostics log in %LOCALAPPDATA%\EyeCareReminder\EyeCareReminder.log (monitor lookups,
    /// updates, unhandled errors). Kept small: at 256 KB it moves to EyeCareReminder.old.log.
    /// Writing never throws.
    /// </summary>
    internal static class Log
    {
        private const long MaxBytes = 256 * 1024;
        private static readonly object Sync = new object();

        public static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EyeCareReminder");

        public static string FilePath => Path.Combine(Folder, "EyeCareReminder.log");

        /// <summary>Tests turn it off.</summary>
        internal static bool Enabled { get; set; } = true;

        public static void Write(string message)
        {
            if (!Enabled)
            {
                return;
            }
            lock (Sync)
            {
                try
                {
                    Directory.CreateDirectory(Folder);
                    var file = new FileInfo(FilePath);
                    if (file.Exists && file.Length > MaxBytes)
                    {
                        string old = Path.Combine(Folder, "EyeCareReminder.old.log");
                        File.Delete(old);
                        File.Move(FilePath, old);
                    }
                    File.AppendAllText(FilePath,
                        $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}", Encoding.UTF8);
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
                    || exception is System.Security.SecurityException)
                {
                    // Logging is best effort.
                }
            }
        }
    }
}
