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
    /// <see cref="Install"/> starts it. <see cref="State"/> is shown in the settings dialog, whose
    /// opening checks again if the last check is an hour old (<see cref="CheckIfStale"/>).
    /// Development builds (0.0.x) never check.
    /// </summary>
    internal sealed class Updater : IDisposable
    {
        private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(12);
        private const int TimeoutMs = 60 * 1000;

        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly Version current;
        private readonly Func<CheckResult> find;
        private bool checking;
        private DateTime? lastCheck;

        public Updater(Version current) : this(current, null)
        {
        }

        /// <param name="find">Replaces the GitHub check and download (tests).</param>
        internal Updater(Version current, Func<CheckResult> find)
        {
            this.current = current;
            this.find = find ?? FindAndDownload;
            State = Updates.IsDevelopmentBuild(current) ? UpdateState.Disabled : UpdateState.NotChecked;
            timer.Tick += (s, e) => Check();
        }

        /// <summary>Raised on the UI thread after each check that found a downloaded, newer release.</summary>
        public event Action<ReleaseAsset> UpdateReady;

        /// <summary>Raised on the UI thread when <see cref="State"/> or <see cref="Ready"/> changes.</summary>
        public event Action StateChanged;

        /// <summary>The downloaded newer release, or null.</summary>
        public ReleaseAsset Ready { get; private set; }

        public UpdateState State { get; private set; }

        /// <summary>The outcome of a check: the downloaded newer release, or none; Failed if the check failed.</summary>
        internal sealed class CheckResult
        {
            public static readonly CheckResult UpToDate = new CheckResult(null, false);
            public static readonly CheckResult Failure = new CheckResult(null, true);

            public CheckResult(ReleaseAsset release, bool failed)
            {
                Release = release;
                Failed = failed;
            }

            public ReleaseAsset Release { get; }

            public bool Failed { get; }
        }

        public static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EyeCareReminder", "Updates");

        public void Start()
        {
            if (State == UpdateState.Disabled)
            {
                return;
            }
            timer.Interval = (int)FirstCheckDelay.TotalMilliseconds;
            timer.Start();
        }

        /// <summary>Checks now (in the background, call it on the UI thread) unless a check is running.</summary>
        public void Check()
        {
            if (State == UpdateState.Disabled || checking)
            {
                return;
            }
            timer.Interval = (int)CheckInterval.TotalMilliseconds;
            checking = true;
            SetState(UpdateState.Checking);
            Task.Run(find).ContinueWith(task =>
            {
                checking = false;
                lastCheck = DateTime.Now;
                var result = task.Status == TaskStatus.RanToCompletion && task.Result != null ? task.Result : CheckResult.Failure;
                if (result.Release != null)
                {
                    Ready = result.Release;
                    SetState(UpdateState.Available);
                    UpdateReady?.Invoke(result.Release);
                }
                else if (result.Failed)
                {
                    // A release downloaded earlier can still be installed.
                    SetState(Ready != null ? UpdateState.Available : UpdateState.Failed);
                }
                else
                {
                    Ready = null;
                    SetState(UpdateState.UpToDate);
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Checks now if the last check is an hour old or there was none (the settings dialog opens).</summary>
        public void CheckIfStale()
        {
            if (Updates.IsStale(lastCheck, DateTime.Now, StaleAfter))
            {
                Check();
            }
        }

        private static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

        private void SetState(UpdateState state)
        {
            State = state;
            StateChanged?.Invoke();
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
                SetState(UpdateState.NotChecked);
                return false;
            }
            Log.Write($"Starting the update {path}");
            Process.Start(new ProcessStartInfo("msiexec.exe", $"/i \"{path}\"") { UseShellExecute = true })?.Dispose();
            return true;
        }

        public void Dispose() => timer.Dispose();

        /// <summary>The newer release, downloaded; none if there is none; Failed if the check or download fails (logged).</summary>
        private CheckResult FindAndDownload()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var release = Updates.Parse(DownloadString(Updates.LatestReleaseUrl), Updates.WindowsAssetName);
                Directory.CreateDirectory(Folder);
                DeleteOtherFiles(release != null && Updates.IsNewer(current, release.Version) ? release.Name : null);
                if (release == null || !Updates.IsNewer(current, release.Version))
                {
                    return CheckResult.UpToDate;
                }
                string path = Path.Combine(Folder, release.Name);
                if (File.Exists(path) && (release.Sha256 == null || FileSha256(path) == release.Sha256))
                {
                    return new CheckResult(release, false);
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
                    return CheckResult.Failure;
                }
                File.Delete(path);
                File.Move(partial, path);
                Log.Write($"Update {release.Name} downloaded");
                return new CheckResult(release, false);
            }
            catch (Exception exception) when (exception is WebException || exception is IOException
                || exception is UnauthorizedAccessException || exception is InvalidOperationException
                || exception is NotSupportedException)
            {
                Log.Write("Update check failed: " + exception.Message);
                return CheckResult.Failure;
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
