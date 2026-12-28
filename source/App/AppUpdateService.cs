using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace RaidRescue
{
    public sealed class AppUpdateResult
    {
        public bool Success { get; set; }
        public bool UpdateAvailable { get; set; }
        public bool CanAutoUpdate { get; set; }
        public bool ReadyToRestart { get; set; }
        public string Error { get; set; }
        public string CurrentVersion { get; set; }
        public string LatestVersion { get; set; }
        public string TagName { get; set; }
        public string ReleaseUrl { get; set; }
        public string AssetUrl { get; set; }
        public string AssetDigest { get; set; }
        public long AssetSize { get; set; }
    }

    public sealed class AppUpdateStartupStatus
    {
        public bool HasStatus { get; set; }
        public bool Success { get; set; }
        public string Version { get; set; }
        public string Error { get; set; }
    }

    internal sealed class GitHubReleaseAsset
    {
        public string name { get; set; }
        public string state { get; set; }
        public string browser_download_url { get; set; }
        public string digest { get; set; }
        public long size { get; set; }
    }

    internal sealed class GitHubRelease
    {
        public string tag_name { get; set; }
        public string html_url { get; set; }
        public bool draft { get; set; }
        public bool prerelease { get; set; }
        public List<GitHubReleaseAsset> assets { get; set; }
    }

    internal sealed class TimedWebClient : WebClient
    {
        protected override WebRequest GetWebRequest(Uri address)
        {
            WebRequest request = base.GetWebRequest(address);
            request.Timeout = 10000;
            HttpWebRequest http = request as HttpWebRequest;
            if (http != null)
            {
                http.ReadWriteTimeout = 15000;
                http.AutomaticDecompression =
                    DecompressionMethods.GZip | DecompressionMethods.Deflate;
            }
            return request;
        }
    }

    internal static class AppUpdateService
    {
        private const string LatestReleaseApi =
            "https://api.github.com/repos/Cooperkit/ScrapLab/releases/latest";
        private const string ReleasePrefix =
            "https://github.com/Cooperkit/ScrapLab/releases/";
        private const string LegacyDownloadPathPrefix =
            "/Cooperkit/Raid-Rescue/releases/download/";
        private const string ScrapLabDownloadPathPrefix =
            "/Cooperkit/ScrapLab/releases/download/";
        private const string LegacyReleasePathPrefix =
            "/Cooperkit/Raid-Rescue/releases";
        private const string ScrapLabReleasePathPrefix =
            "/Cooperkit/ScrapLab/releases";
        private const string UpdaterFileName = "ScrapLab.Updater.exe";
        private const string UpdaterProduct =
            "ScrapLab Updater for Scrap Mechanic";
        private static AppUpdateStartupStatus startupStatus = new AppUpdateStartupStatus();
        private static Timer cleanupTimer;

        public static string CurrentVersion
        {
            get
            {
                return FormatVersion(
                    Assembly.GetExecutingAssembly().GetName().Version);
            }
        }

        public static AppUpdateResult CheckForUpdates()
        {
            AppUpdateResult result = NewResult();
            try
            {
                EnableTls12();
                string json;
                using (TimedWebClient client = CreateWebClient())
                    json = client.DownloadString(LatestReleaseApi);
                GitHubRelease release =
                    Serializer().Deserialize<GitHubRelease>(json);
                if (release == null || release.draft || release.prerelease)
                    throw new InvalidDataException(
                        "GitHub did not return a stable ScrapLab release.");

                Version latest;
                if (!TryParseReleaseVersion(release.tag_name, out latest))
                    throw new InvalidDataException(
                        "The latest GitHub release has an unreadable version.");
                if (!IsOfficialReleaseUrl(release.html_url))
                    throw new InvalidDataException(
                        "GitHub returned an unexpected release address.");

                result.TagName = release.tag_name ?? "";
                result.LatestVersion = FormatVersion(latest);
                result.ReleaseUrl = release.html_url;
                result.UpdateAvailable =
                    CompareVersions(latest, CurrentAssemblyVersion()) > 0;
                result.Success = true;

                ConfigureBundleAsset(result, release, HasValidUpdater());
                return result;
            }
            catch (Exception exception)
            {
                result.Success = false;
                result.Error =
                    "ScrapLab could not reach GitHub right now. " +
                    FriendlyMessage(exception);
                return result;
            }
        }

        internal static void ConfigureBundleAsset(AppUpdateResult result, GitHubRelease release, bool validUpdater)
        {
            string name = "ScrapLab-" + result.LatestVersion + ".zip";
            GitHubReleaseAsset bundle = FindReleaseAsset(release.assets, name);
            if (bundle != null)
            {
                result.AssetUrl = bundle.browser_download_url ?? "";
                result.AssetDigest = NormalizeDigest(bundle.digest);
                result.AssetSize = bundle.size;
            }
            result.CanAutoUpdate = validUpdater && IsOfficialDownloadUrl(result.AssetUrl) &&
                IsSha256(result.AssetDigest) && result.AssetSize > 0 &&
                result.AssetSize <= BundleUpdate.MaximumBytes &&
                IsBundleUrl(result.AssetUrl, release.tag_name, name);
            if (result.UpdateAvailable && !result.CanAutoUpdate)
                result.Error = "Open GitHub and extract the complete ScrapLab ZIP into a writable folder. " +
                    "Keep every file and the WorldMap folder together; this release cannot be installed automatically.";
        }

        internal static bool IsBundleUrl(string value, string tag, string name)
        {
            Uri uri;
            return IsOfficialDownloadUrl(value) && Uri.TryCreate(value, UriKind.Absolute, out uri) &&
                uri.AbsolutePath.EndsWith("/" + Uri.EscapeDataString(tag ?? "") + "/" + name, StringComparison.Ordinal);
        }

        public static AppUpdateResult PrepareAndLaunchUpdate(string latestVersion)
        {
            AppUpdateResult result = NewResult();
            string directory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            using (Mutex gate = BundleUpdate.Gate(directory))
            {
                bool entered = false, staged = false;
                try
                {
                    Version expected;
                    if (!TryParseReleaseVersion(latestVersion, out expected) ||
                        CompareVersions(expected, CurrentAssemblyVersion()) <= 0)
                        throw new InvalidDataException("The selected release is not newer than this copy.");
                    entered = BundleUpdate.Enter(gate, 0);
                    if (!entered) throw new IOException("Another update is already running.");
                    // Resolve URLs/digests again at installation time; never trust a
                    // stale browser payload to choose executable content.
                    result = CheckForUpdates();
                    if (!result.Success || !result.UpdateAvailable || !result.CanAutoUpdate ||
                        !String.Equals(result.LatestVersion, FormatVersion(expected), StringComparison.Ordinal))
                        throw new InvalidDataException("The release changed or is unavailable. Check for updates again.");
                    string state = BundleUpdate.State(directory);
                    if (state == "applying" || state == "rolling-back")
                        throw new IOException("An interrupted update needs recovery. Close ScrapLab and run ScrapLab.Updater.exe.");
                    BundleUpdate.Cleanup(directory);
                    string stage = BundleUpdate.Stage(directory);
                    Directory.CreateDirectory(stage); staged = true;
                    string zip = Path.Combine(stage, "package.zip");
                    DownloadBundle(result.AssetUrl, zip, result.AssetSize);
                    BundleUpdate.Extract(zip, Path.Combine(stage, "payload"), result.AssetDigest,
                        result.LatestVersion, Assembly.GetExecutingAssembly().Location);
                    BundleUpdate.AtomicText(Path.Combine(stage, "state"), "prepared");
                    BundleUpdate.LaunchWorker(directory, "--apply-bundle", Process.GetCurrentProcess().Id, result.LatestVersion);
                    result.Success = true; result.ReadyToRestart = true;
                    return result;
                }
                catch (Exception ex)
                {
                    if (staged) try { BundleUpdate.Cleanup(directory); } catch { }
                    result.Success = false; result.ReadyToRestart = false;
                    result.Error = "The update was not installed. " + FriendlyMessage(ex);
                    return result;
                }
                finally { if (entered) gate.ReleaseMutex(); }
            }
        }

        private static void DownloadBundle(string url, string path, long expected)
        {
            EnableTls12();
            Uri current = new Uri(url);
            for (int redirects = 0; redirects <= 5; redirects++)
            {
                if (current.Scheme != "https" || !current.IsDefaultPort || current.UserInfo.Length != 0 ||
                    !(current.Host == "github.com" || current.Host == "release-assets.githubusercontent.com" ||
                      current.Host == "objects.githubusercontent.com"))
                    throw new InvalidDataException("The download redirected outside GitHub's HTTPS asset service.");
                var request = (HttpWebRequest)WebRequest.Create(current);
                request.AllowAutoRedirect = false; request.Timeout = 15000; request.ReadWriteTimeout = 15000;
                request.UserAgent = "ScrapLab/" + CurrentVersion;
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    int code = (int)response.StatusCode;
                    if (code == 301 || code == 302 || code == 303 || code == 307 || code == 308)
                    { current = new Uri(current, response.Headers["Location"]); continue; }
                    if (code != 200 || (response.ContentLength >= 0 && response.ContentLength != expected))
                        throw new InvalidDataException("The release download has an unexpected size or response.");
                    using (var input = response.GetResponseStream())
                    using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        var clock = Stopwatch.StartNew();
                        byte[] buffer = new byte[65536]; long copied = 0; int count;
                        while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
                        {
                            copied += count;
                            if (copied > expected || copied > BundleUpdate.MaximumBytes || clock.Elapsed.TotalMinutes > 5)
                                throw new InvalidDataException("The update exceeded its download size or time limit.");
                            output.Write(buffer, 0, count);
                        }
                        if (copied != expected) throw new InvalidDataException("The update download is incomplete.");
                        output.Flush(true);
                    }
                    return;
                }
            }
            throw new InvalidDataException("The release download redirected too many times.");
        }

        // Called before the UI (and before WebView2 types are loaded).
        internal static bool CheckInstallationAtStartup()
        {
            string root = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            using (Mutex gate = BundleUpdate.Gate(root))
            {
                if (!BundleUpdate.Enter(gate, 5000))
                    throw new IOException("ScrapLab is updating. Wait for the updater to reopen the app.");
                try
                {
                    string state = BundleUpdate.State(root);
                    if (state == "applying" || state == "rolling-back" || state == "prepared")
                    {
                        BundleUpdate.LaunchWorker(root, "--recover", Process.GetCurrentProcess().Id, "");
                        return false;
                    }
                    if (state != "" && state != "committed" && state != "rolled-back")
                        throw new InvalidDataException("The update recovery state is invalid. Keep its backup folder and reinstall the complete ZIP.");
                    BundleUpdate.VerifyDirectory(root, CurrentVersion, null);
                    string status = Path.Combine(BundleUpdate.Stage(root), "result.json");
                    try
                    {
                        BundleUpdate.NoLinks(status);
                        if (File.Exists(status) && new FileInfo(status).Length < 65536)
                        {
                            UpdateStatus saved = BundleUpdate.Json().Deserialize<UpdateStatus>(File.ReadAllText(status));
                            if (saved != null) startupStatus = new AppUpdateStartupStatus {
                                HasStatus = true, Success = saved.Success, Version = saved.Version, Error = saved.Error
                            };
                            File.Delete(status);
                        }
                    }
                    catch { /* A missing or unreadable toast cannot block a verified app. */ }
                    return true;
                }
                finally { gate.ReleaseMutex(); }
            }
        }

        public static AppUpdateStartupStatus ConsumeStartupStatus()
        {
            var result = startupStatus;
            startupStatus = new AppUpdateStartupStatus();
            return result;
        }

        public static void ScheduleCleanup()
        {
            cleanupTimer = new Timer(
                delegate { CleanupStaleFiles(); },
                null, 5000, Timeout.Infinite);
        }

        public static bool OpenOfficialRelease(string url)
        {
            try
            {
                if (!IsOfficialReleaseUrl(url))
                    return false;
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
                return true;
            }
            catch { return false; }
        }

        private static AppUpdateResult NewResult()
        {
            return new AppUpdateResult
            {
                CurrentVersion = CurrentVersion,
                LatestVersion = "",
                TagName = "",
                ReleaseUrl = ReleasePrefix + "latest",
                AssetUrl = "",
                AssetDigest = ""
            };
        }

        private static bool HasValidUpdater()
        {
            try
            {
                CompanionSecurity.ValidateCompanion(
                    CompanionSecurity.GetSibling(UpdaterFileName),
                    UpdaterProduct, true);
                return true;
            }
            catch { return false; }
        }


        private static TimedWebClient CreateWebClient()
        {
            TimedWebClient client = new TimedWebClient();
            client.Headers[HttpRequestHeader.UserAgent] =
                "ScrapLab/" + CurrentVersion;
            client.Headers[HttpRequestHeader.Accept] =
                "application/vnd.github+json";
            client.Headers["X-GitHub-Api-Version"] = "2022-11-28";
            return client;
        }

        private static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer
            {
                MaxJsonLength = 1024 * 1024
            };
        }

        private static GitHubReleaseAsset FindReleaseAsset(
            List<GitHubReleaseAsset> assets, string expectedName)
        {
            if (assets == null)
                return null;
            foreach (GitHubReleaseAsset asset in assets)
            {
                if (asset != null &&
                    String.Equals(
                        asset.name, expectedName,
                        StringComparison.OrdinalIgnoreCase) &&
                    (String.IsNullOrEmpty(asset.state) ||
                     String.Equals(
                        asset.state, "uploaded",
                        StringComparison.OrdinalIgnoreCase)))
                    return asset;
            }
            return null;
        }

        internal static void VerifyDownloadedExecutable(
            string path,
            string digest,
            Version expected,
            string expectedProduct)
        {
            FileInfo file = new FileInfo(path);
            if (!file.Exists || file.Length < 50000 ||
                file.Length > 12 * 1024 * 1024)
                throw new InvalidDataException(
                    "A downloaded executable has an unexpected size.");
            if (!HashesEqual(digest, ComputeSha256(path)))
                throw new InvalidDataException(
                    "A downloaded executable does not match GitHub's SHA-256 digest.");
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
            Version downloaded;
            if (!Version.TryParse(info.FileVersion, out downloaded) ||
                CompareVersions(downloaded, expected) != 0)
                throw new InvalidDataException(
                    "A downloaded executable version does not match the release.");
            if (!String.Equals(
                info.ProductName, expectedProduct, StringComparison.Ordinal))
                throw new InvalidDataException(
                    "A downloaded file has an unexpected product identity.");
        }

        internal static bool IsOfficialDownloadUrl(string value)
        {
            Uri uri;
            return Uri.TryCreate(value, UriKind.Absolute, out uri) &&
                String.Equals(
                    uri.Scheme, Uri.UriSchemeHttps,
                    StringComparison.OrdinalIgnoreCase) &&
                uri.IsDefaultPort && String.IsNullOrEmpty(uri.UserInfo) && String.IsNullOrEmpty(uri.Query) && String.IsNullOrEmpty(uri.Fragment) &&
                String.Equals(
                    uri.Host, "github.com",
                    StringComparison.OrdinalIgnoreCase) &&
                (uri.AbsolutePath.StartsWith(
                    LegacyDownloadPathPrefix,
                    StringComparison.OrdinalIgnoreCase) ||
                 uri.AbsolutePath.StartsWith(
                    ScrapLabDownloadPathPrefix,
                    StringComparison.OrdinalIgnoreCase));
        }

        internal static bool IsOfficialReleaseUrl(string value)
        {
            Uri uri;
            return Uri.TryCreate(value, UriKind.Absolute, out uri) &&
                String.Equals(
                    uri.Scheme, Uri.UriSchemeHttps,
                    StringComparison.OrdinalIgnoreCase) &&
                uri.IsDefaultPort && String.IsNullOrEmpty(uri.UserInfo) && String.IsNullOrEmpty(uri.Query) && String.IsNullOrEmpty(uri.Fragment) &&
                String.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) &&
                (uri.AbsolutePath.Equals(LegacyReleasePathPrefix, StringComparison.OrdinalIgnoreCase) ||
                 uri.AbsolutePath.StartsWith(LegacyReleasePathPrefix + "/", StringComparison.OrdinalIgnoreCase) ||
                 uri.AbsolutePath.Equals(ScrapLabReleasePathPrefix, StringComparison.OrdinalIgnoreCase) ||
                 uri.AbsolutePath.StartsWith(ScrapLabReleasePathPrefix + "/", StringComparison.OrdinalIgnoreCase));
        }

        internal static bool IsSha256(string value)
        {
            if (String.IsNullOrEmpty(value) || value.Length != 64)
                return false;
            foreach (char character in value)
            {
                if (!Uri.IsHexDigit(character))
                    return false;
            }
            return true;
        }

        internal static string ComputeSha256(string path)
        {
            using (FileStream stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (SHA256 algorithm = SHA256.Create())
            {
                StringBuilder result = new StringBuilder(64);
                foreach (byte value in algorithm.ComputeHash(stream))
                    result.Append(value.ToString("X2"));
                return result.ToString();
            }
        }

        private static string NormalizeDigest(string value)
        {
            string digest = (value ?? "").Trim();
            int split = digest.IndexOf(':');
            if (split >= 0)
            {
                if (!String.Equals(
                    digest.Substring(0, split), "sha256",
                    StringComparison.OrdinalIgnoreCase))
                    return "";
                digest = digest.Substring(split + 1);
            }
            return digest.ToUpperInvariant();
        }

        private static bool HashesEqual(string left, string right)
        {
            return String.Equals(
                left, right, StringComparison.OrdinalIgnoreCase);
        }

        private static Version CurrentAssemblyVersion()
        {
            return Assembly.GetExecutingAssembly().GetName().Version;
        }

        private static bool TryParseReleaseVersion(
            string value, out Version version)
        {
            version = null;
            if (String.IsNullOrWhiteSpace(value))
                return false;
            string clean = value.Trim();
            if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                clean = clean.Substring(1);
            Version parsed;
            if (!Version.TryParse(clean, out parsed))
                return false;
            version = NormalizeVersion(parsed);
            return true;
        }

        private static Version NormalizeVersion(Version version)
        {
            return new Version(
                Math.Max(0, version.Major),
                Math.Max(0, version.Minor),
                Math.Max(0, version.Build),
                Math.Max(0, version.Revision));
        }

        private static int CompareVersions(Version left, Version right)
        {
            return NormalizeVersion(left).CompareTo(
                NormalizeVersion(right));
        }

        private static string FormatVersion(Version version)
        {
            Version normalized = NormalizeVersion(version);
            return normalized.Major + "." +
                normalized.Minor + "." + normalized.Build;
        }


        private static void EnableTls12()
        {
            ServicePointManager.SecurityProtocol |=
                (SecurityProtocolType)3072;
        }

        private static string FriendlyMessage(Exception exception)
        {
            if (exception == null)
                return "An unknown error occurred.";
            WebException web = exception as WebException;
            if (web != null && web.Response is HttpWebResponse)
            {
                return "GitHub returned HTTP " +
                    ((int)((HttpWebResponse)web.Response).StatusCode) + ".";
            }
            return exception.Message;
        }

        private static void CleanupStaleFiles()
        {
            string root = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            try
            {
                using (Mutex gate = BundleUpdate.Gate(root))
                {
                    if (!BundleUpdate.Enter(gate, 0)) return;
                    try
                    {
                        string state = BundleUpdate.State(root);
                        if (state == "committed" || state == "rolled-back") BundleUpdate.Cleanup(root);
                    }
                    finally { gate.ReleaseMutex(); }
                }
            }
            catch { /* Recovery remains available; never erase a pending journal. */ }
        }

    }
}
