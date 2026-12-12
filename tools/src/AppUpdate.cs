using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

[assembly: AssemblyVersion(UsbAudio.AppUpdate.CurrentVersion)]
[assembly: AssemblyFileVersion(UsbAudio.AppUpdate.CurrentVersion)]

namespace UsbAudio
{
    sealed class AppUpdate
    {
        internal const string CurrentVersion = "1.0.9";
        private const string Repository = "zWarMob/fat-yt-drive";
        private const string AssetName = "Yt-Usb.exe";
        private const string LegacyAssetName = "Save-YouTube-Audio.exe";
        // The .NET 4.0 reference enum predates its named TLS 1.2 member.
        private const SecurityProtocolType Tls12 = (SecurityProtocolType)3072;
        private const int MaxDownload = 5 * 1024 * 1024;
        public readonly Version Version;
        internal readonly Uri Download;
        internal readonly string Digest;
        internal readonly int Size;

        private AppUpdate(Version version, Uri download, string digest, int size)
        {
            Version = version;
            Download = download;
            Digest = digest;
            Size = size;
        }

        public static AppUpdate Check()
        {
            try
            {
                using (var response = Request(new Uri("https://api.github.com/repos/" + Repository + "/releases/latest")))
                using (var reader = new StreamReader(response.GetResponseStream()))
                    return ReadRelease(reader.ReadToEnd(), new Version(CurrentVersion));
            }
            catch (WebException error)
            {
                using (var response = error.Response as HttpWebResponse)
                {
                    if (response != null && response.StatusCode == HttpStatusCode.NotFound)
                        throw new IOException("The repository is private or it has no published release yet.", error);
                }
                throw;
            }
        }

        internal static AppUpdate ReadRelease(string json, Version installed)
        {
            var release = new JavaScriptSerializer().Deserialize<Release>(json);
            Version version;
            if (release == null || !Regex.IsMatch(release.tag_name ?? "", @"^v\d+\.\d+\.\d+$") ||
                !Version.TryParse(release.tag_name.Substring(1), out version) || release.draft || release.prerelease)
                throw new IOException("GitHub did not return a stable release version.");
            if (version <= installed)
                return null;

            var assets = release.assets ?? new Asset[0];
            var asset = assets.FirstOrDefault(candidate => candidate.name == AssetName) ??
                assets.FirstOrDefault(candidate => candidate.name == LegacyAssetName);
            string url = "https://github.com/" + Repository + "/releases/download/" + release.tag_name + "/" +
                (asset == null ? AssetName : asset.name);
            if (asset == null || asset.browser_download_url != url || asset.size <= 0 || asset.size > MaxDownload ||
                !Regex.IsMatch(asset.digest ?? "", @"^sha256:[a-fA-F0-9]{64}$"))
                throw new IOException("The GitHub release is missing a verifiable app download.");

            byte[] hash = Enumerable.Range(0, 32).Select(i => Convert.ToByte(asset.digest.Substring(7 + 2 * i, 2), 16)).ToArray();
            return new AppUpdate(version, new Uri(url), Convert.ToBase64String(hash), asset.size);
        }

        public void StageAndStart(string app, bool english)
        {
            string folder = StagingFolder(app);
            Directory.CreateDirectory(folder);
            if (File.Exists(Path.Combine(folder, "previous.exe")))
                throw new IOException("A previous update backup is still present in tools\\.app-update. See README.md.");
            string staged = Path.Combine(folder, "download.exe");
            string helper = Path.Combine(folder, "helper.exe");
            bool started = false;
            try
            {
                DownloadFile(staged);
                File.Copy(app, helper, true);
                int parent = Process.GetCurrentProcess().Id;
                string args = "--apply-update " + parent.ToString(CultureInfo.InvariantCulture) + " " +
                    Audio.Quote(app) + " " + Audio.Quote(Digest) + " " + (english ? "en" : "bg");
                using (Process.Start(new ProcessStartInfo(helper, args) { UseShellExecute = false })) { }
                started = true;
            }
            finally
            {
                if (!started)
                    File.Delete(staged);
            }
        }

        public static void Apply(int parent, string app, string digest, bool english)
        {
            Process process = null;
            try { process = Process.GetProcessById(parent); }
            catch (ArgumentException) { /* The original window already closed. */ }
            using (process)
            {
                if (process != null && !process.WaitForExit(30000))
                    throw new IOException("The original app did not close in time. No update was installed.");
            }

            string folder = StagingFolder(app);
            string staged = Path.Combine(folder, "download.exe");
            string backup = Path.Combine(folder, "previous.exe");
            if (AutoOpen.Hash(staged) != digest)
                throw new IOException("The downloaded file did not match the release checksum.");
            string originalDigest = AutoOpen.Hash(app);
            var autoOpen = new AutoOpen();
            SwapFiles(app, staged, backup, delegate
            {
                autoOpen.UpdateRegistration(app, originalDigest, digest);
                try
                {
                    using (Process.Start(new ProcessStartInfo(app, english ? "--english" : "") { UseShellExecute = false })) { }
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    autoOpen.UpdateRegistration(app, digest, originalDigest);
                    throw;
                }
            });
        }

        internal static void SwapFiles(string app, string staged, string backup, Action start)
        {
            // Same-volume renames also work on FAT32. Keep the old app until Windows starts the new one.
            File.Move(app, backup);
            bool moved = false;
            bool started = false;
            try
            {
                File.Move(staged, app);
                moved = true;
                start();
                started = true;
            }
            finally
            {
                if (!started)
                {
                    if (moved)
                        File.Move(app, staged);
                    File.Move(backup, app);
                }
            }
            File.Delete(backup);
        }

        private static string StagingFolder(string app)
        {
            return Path.Combine(Path.GetDirectoryName(app), "tools", ".app-update");
        }

        private void DownloadFile(string path)
        {
            Uri next = Download;
            for (int hop = 0; hop < 5; hop++)
            {
                if (!TrustedDownloadHost(next))
                    throw new IOException("GitHub redirected the update to an unexpected address.");
                using (var response = Request(next))
                {
                    if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                    {
                        if (!Uri.TryCreate(next, response.Headers[HttpResponseHeader.Location], out next))
                            throw new IOException("GitHub returned an invalid update redirect.");
                        continue;
                    }
                    if (response.StatusCode != HttpStatusCode.OK)
                        throw new IOException("GitHub did not return the update file.");
                    using (var stream = response.GetResponseStream())
                    using (var file = File.Create(path))
                    {
                        var buffer = new byte[8192];
                        int count;
                        while ((count = stream.Read(buffer, 0, buffer.Length)) != 0)
                        {
                            if (file.Position + count > Size)
                                throw new IOException("The update download is larger than advertised.");
                            file.Write(buffer, 0, count);
                        }
                        if (file.Length != Size)
                            throw new IOException("The update download was incomplete.");
                    }
                    if (AutoOpen.Hash(path) != Digest)
                        throw new IOException("The downloaded file did not match the release checksum.");
                    return;
                }
            }
            throw new IOException("GitHub returned too many redirects for the update.");
        }

        internal static bool TrustedDownloadHost(Uri uri)
        {
            return uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
                (uri.Host == "github.com" || uri.Host == "release-assets.githubusercontent.com" || uri.Host == "objects.githubusercontent.com");
        }

        private static HttpWebResponse Request(Uri uri)
        {
            ConfigureTls();
            var request = WebRequest.CreateHttp(uri);
            request.UserAgent = "Yt-Usb/" + CurrentVersion;
            request.AllowAutoRedirect = false;
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            return (HttpWebResponse)request.GetResponse();
        }

        internal static void ConfigureTls()
        {
            ServicePointManager.SecurityProtocol = Tls12;
        }

        private sealed class Release
        {
            public string tag_name { get; set; }
            public bool draft { get; set; }
            public bool prerelease { get; set; }
            public Asset[] assets { get; set; }
        }

        private sealed class Asset
        {
            public string name { get; set; }
            public string browser_download_url { get; set; }
            public string digest { get; set; }
            public int size { get; set; }
        }
    }
}
