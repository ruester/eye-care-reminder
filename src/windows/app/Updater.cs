using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace EyeCareReminder
{
    /// <summary>
    /// Checks GitHub for a newer release a minute after the start and then every 12 hours,
    /// downloads its MSI to %LOCALAPPDATA%\EyeCareReminder\Updates (verified against GitHub's
    /// SHA-256 digest) and reports it with <see cref="UpdateReady"/> on the UI thread;
    /// <see cref="Install"/> starts it. Development builds (0.0.x) never check.
    /// </summary>
    internal sealed class Updater : IDisposable
    {
        private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(12);
        private const int TimeoutMs = 60 * 1000;

        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly Version current;
        private bool checking;

        public Updater(Version current)
        {
            this.current = current;
            timer.Tick += (s, e) => Check();
        }

        /// <summary>Raised on the UI thread after each check that found a downloaded, newer release.</summary>
        public event Action<ReleaseAsset> UpdateReady;

        /// <summary>The downloaded newer release, or null.</summary>
        public ReleaseAsset Ready { get; private set; }

        public static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EyeCareReminder", "Updates");

        public void Start()
        {
            if (Updates.IsDevelopmentBuild(current))
            {
                return;
            }
            timer.Interval = (int)FirstCheckDelay.TotalMilliseconds;
            timer.Start();
        }

        /// <summary>Checks now (in the background) unless a check is running.</summary>
        public void Check()
        {
            timer.Interval = (int)CheckInterval.TotalMilliseconds;
            if (checking)
            {
                return;
            }
            checking = true;
            Task.Run(() => FindAndDownload()).ContinueWith(task =>
            {
                checking = false;
                if (task.Status == TaskStatus.RanToCompletion && task.Result != null)
                {
                    Ready = task.Result;
                    UpdateReady?.Invoke(task.Result);
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Starts the downloaded MSI (its wizard asks for elevation and closes this app); false if it is gone or changed.</summary>
        public bool Install()
        {
            var release = Ready;
            if (release == null)
            {
                return false;
            }
            string path = Path.Combine(Folder, release.Name);
            if (!File.Exists(path) || (release.Sha256 != null && FileSha256(path) != release.Sha256))
            {
                Log.Write($"Update {release.Name} is missing or changed: not installed");
                Ready = null;
                return false;
            }
            Log.Write($"Starting the update {path}");
            Process.Start(new ProcessStartInfo("msiexec.exe", $"/i \"{path}\"") { UseShellExecute = true })?.Dispose();
            return true;
        }

        public void Dispose() => timer.Dispose();

        /// <summary>The newer release, downloaded; null if there is none or it fails (logged).</summary>
        private ReleaseAsset FindAndDownload()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var release = Updates.Parse(DownloadString(Updates.LatestReleaseUrl), Updates.WindowsAssetName);
                Directory.CreateDirectory(Folder);
                DeleteOtherFiles(release != null && Updates.IsNewer(current, release.Version) ? release.Name : null);
                if (release == null || !Updates.IsNewer(current, release.Version))
                {
                    return null;
                }
                string path = Path.Combine(Folder, release.Name);
                if (File.Exists(path) && (release.Sha256 == null || FileSha256(path) == release.Sha256))
                {
                    return release;
                }
                string partial = path + ".part";
                using (var client = new TimeoutWebClient())
                {
                    client.Headers[HttpRequestHeader.UserAgent] = UserAgent;
                    client.DownloadFile(release.Url, partial);
                }
                if (release.Sha256 != null && FileSha256(partial) != release.Sha256)
                {
                    File.Delete(partial);
                    Log.Write($"Update {release.Name}: SHA-256 mismatch, discarded");
                    return null;
                }
                File.Delete(path);
                File.Move(partial, path);
                Log.Write($"Update {release.Name} downloaded");
                return release;
            }
            catch (Exception exception) when (exception is WebException || exception is IOException
                || exception is UnauthorizedAccessException || exception is InvalidOperationException
                || exception is NotSupportedException)
            {
                Log.Write("Update check failed: " + exception.Message);
                return null;
            }
        }

        private string UserAgent => "EyeCareReminder/" + AppVersion.Display(current).Substring(1);

        private string DownloadString(string url)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = UserAgent;
            request.Accept = "application/vnd.github+json";
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            using (var response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream()))
            {
                return reader.ReadToEnd();
            }
        }

        /// <summary>Removes earlier downloads (keeps <paramref name="keep"/> and its partial download).</summary>
        private static void DeleteOtherFiles(string keep)
        {
            foreach (var file in Directory.GetFiles(Folder)
                .Where(file => keep == null || !Path.GetFileName(file).StartsWith(keep, StringComparison.OrdinalIgnoreCase)))
            {
                File.Delete(file);
            }
        }

        private static string FileSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                return string.Concat(sha.ComputeHash(stream).Select(b => b.ToString("x2")));
            }
        }

        private sealed class TimeoutWebClient : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                var request = base.GetWebRequest(address);
                request.Timeout = TimeoutMs;
                if (request is HttpWebRequest http)
                {
                    http.ReadWriteTimeout = TimeoutMs;
                }
                return request;
            }
        }
    }
}
