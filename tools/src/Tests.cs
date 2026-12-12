using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace UsbAudio
{
    static class Tests
    {
        private const string Id = "Ab_Cd-EfG12";
        private const string OtherId = "ab_Cd-EfG12";

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--updater-only")
            {
                CheckUpdater(args[1]);
                CheckAutoOpenFooter(args[1]);
                Console.WriteLine("Release selection, update rollback, and auto-open toggle checks passed.");
                return;
            }
            if (args.Length == 3 && args[0] == "--metadata-only")
            {
                CheckMetadata(args[1], args[2]);
                return;
            }

            string app = args[0];
            string root = args[1];
            string fixture = args[2];
            var audio = new Audio(root);
            CheckUpdater(root);
            Check(Audio.VideoId("https://www.youtube.com/watch?list=PLdemo&v=" + Id) == Id, "watch link");
            Check(Audio.VideoId("https://youtu.be/" + Id + "?si=demo") == Id, "share link");
            Check(Audio.VideoId("https://www.youtube.com/shorts/" + Id) == Id, "Shorts link");
            Check(Audio.VideoId("https://www.youtube.com.evil.example/watch?v=" + Id) == null, "non-YouTube link");
            Check(Audio.VideoId("https://www.youtube.com/playlist?list=PLdemo") == null, "playlist link");
            Check(Audio.FileName("My mix.mp3") == "My mix.mp3" && Audio.FileName("../Music") == null &&
                Audio.FileName("LPT1.recording") == null, "filename validation");
            Check(audio.SavedTracks().Length == 0, "list is empty before the first save");

            Directory.CreateDirectory(audio.Music);
            var video = new Preview { id = Id, title = "Video title" };
            string encoded = audio.Encode(fixture, Path.Combine(audio.Music, "Custom audio name.mp3"), video, null);
            string renamed = Path.Combine(audio.Music, "Renamed in Explorer.mp3");
            File.Move(encoded, renamed);
            Check(audio.FindSaved(Id) == renamed, "detect the same video after renaming");
            Check(audio.Save(video, "Another title.mp3") == renamed, "don't download a duplicate");
            Check(audio.FindSaved(OtherId) == null, "IDs are case-sensitive");
            try
            {
                audio.Save(new Preview { id = OtherId }, Path.GetFileName(renamed));
                throw new Exception("Expected a filename collision");
            }
            catch (IOException error) { Check(error.Message.Contains("already in Music"), "protect another video at the same filename"); }
            Console.WriteLine(renamed);

            string newest = Path.Combine(audio.Music, "Z - Newer recording.MP3");
            File.Copy(renamed, newest);
            File.SetLastWriteTimeUtc(renamed, DateTime.UtcNow.AddMinutes(-5));
            File.SetLastWriteTimeUtc(newest, DateTime.UtcNow);
            File.WriteAllText(Path.Combine(audio.Music, "Other.mp3x"), "Not an MP3");
            var ordered = new[] { Path.GetFileName(newest), Path.GetFileName(renamed) };
            Check(audio.SavedTracks().SequenceEqual(ordered), "list actual MP3s, newest first");

            string shortcut = Path.Combine(root, "Test Startup.lnk");
            var autoOpen = new AutoOpen(Path.Combine(root, "Test Local AppData"), shortcut);
            Task.Run(delegate { autoOpen.Enable(app); }).GetAwaiter().GetResult();
            Check(autoOpen.Enabled && File.Exists(shortcut), "create the opt-in shortcut in the test folder");
            var registration = File.ReadAllLines(Path.Combine(root, "Test Local AppData", "drive.txt"));
            Check(AutoOpen.FindRegisteredDrive(registration) == app, "discover the actual USB drive by its registered serial and path");
            registration[0] = (uint.Parse(registration[0]) ^ 1).ToString();
            Check(AutoOpen.FindRegisteredDrive(registration) == null, "ignore a different volume");
            autoOpen.Disable();
            Check(!autoOpen.Enabled && !File.Exists(shortcut), "remove the opt-in shortcut");

            Application.EnableVisualStyles();
            using (var window = new AudioWindow(audio, autoOpen))
            {
                window.Show();
                Application.DoEvents();
                var controls = Descendants(window).ToArray();
                var list = controls.OfType<ListBox>().Single();
                var homeView = controls.OfType<Panel>().Single(panel => panel.AccessibleName == "home-view");
                var previewView = controls.OfType<Panel>().Single(panel => panel.AccessibleName == "preview-view");
                Check(window.Visible && window.Text == UiText.Get(Phrase.AppTitle, false) &&
                    homeView.Visible && !previewView.Visible && list.Items.Cast<string>().SequenceEqual(ordered),
                    "launch opens the home view with the saved tracks");
                var globe = controls.OfType<Button>().Single(button => button.AccessibleName == UiText.Get(Phrase.Language, false));
                globe.PerformClick();
                Check(window.Text == UiText.Get(Phrase.AppTitle, true) &&
                    list.AccessibleName == UiText.Get(Phrase.Music, true), "globe switches the whole window to English");
                controls.OfType<TextBox>().Single(box => box.AccessibleName == UiText.Get(Phrase.LinkLabel, true)).Text = "not a link";
                Check(homeView.Visible && !previewView.Visible &&
                    controls.OfType<Label>().Any(label => label.Text == UiText.Get(Phrase.InvalidLink, true)),
                    "invalid links stay on the home view with a clear error");
                window.Close();
            }

            if (args.Length > 3)
            {
                var preview = audio.GetPreview(args[3]);
                using (preview.Thumbnail)
                    Check(preview.title.Length > 0 && preview.Thumbnail.Width > 0, "live preview includes title and JPEG");
                Console.WriteLine("Preview: " + preview.title);
            }
            Console.WriteLine("Audio, duplicate detection, setup, and window checks passed.");
        }

        private static void CheckMetadata(string root, string fixture)
        {
            var audio = new Audio(root);
            Directory.CreateDirectory(audio.Music);
            var video = new Preview { id = Id, title = "Video title", artist = "Изпълнител", track = "Песен", album = "Album" };
            Check(Audio.DefaultName(video) == "Изпълнител - Песен", "suggest artist and track with Unicode preserved");
            Check(Audio.DefaultName(new Preview { id = Id, title = "Video title", artist = "Artist" }) == "Video title",
                "fall back to the video title when track is missing");
            Check(Audio.DefaultName(new Preview { id = Id, title = "Video title", track = "Track" }) == "Video title",
                "fall back to the video title when artist is missing");
            string cover = Path.Combine(root, "cover.jpg");
            using (var image = new Bitmap(1200, 800))
                image.Save(cover, System.Drawing.Imaging.ImageFormat.Jpeg);
            string output = audio.Encode(fixture, Path.Combine(audio.Music, "custom name.mp3"), video, cover);
            Check(audio.FindSaved(Id) == output, "duplicate detection still works with metadata and artwork");
            var info = Probe(root, output);
            var format = (Dictionary<string, object>)info["format"];
            var tags = (Dictionary<string, object>)format["tags"];
            Check((string)tags["artist"] == video.artist && (string)tags["title"] == video.track &&
                (string)tags["album"] == video.album && (string)tags["youtube_video_id"] == Id,
                "MP3 retains artist, track, album, and video ID");
            var streams = ((System.Collections.ArrayList)info["streams"]).Cast<Dictionary<string, object>>().ToArray();
            var sound = streams.Single(s => (string)s["codec_type"] == "audio");
            var imageStream = streams.Single(s => (string)s["codec_type"] == "video");
            Check((string)sound["codec_name"] == "mp3" && (string)sound["sample_rate"] == "44100" &&
                Convert.ToInt32(sound["channels"]) == 2 && (string)sound["bit_rate"] == "192000",
                "audio remains stereo 44.1 kHz 192 kbps MP3");
            Check((string)imageStream["codec_name"] == "mjpeg" && Convert.ToInt32(imageStream["width"]) <= 600 &&
                Convert.ToInt32(imageStream["height"]) <= 600 &&
                Convert.ToInt32(((Dictionary<string, object>)imageStream["disposition"])["attached_pic"]) == 1,
                "JPEG cover is embedded and limited to 600 pixels");

            var fallback = new Preview { id = OtherId, title = "Only video title" };
            string noCover = audio.Encode(fixture, Path.Combine(audio.Music, "no cover.mp3"), fallback, null);
            var fallbackInfo = Probe(root, noCover);
            var fallbackTags = (Dictionary<string, object>)((Dictionary<string, object>)fallbackInfo["format"])["tags"];
            Check((string)fallbackTags["title"] == fallback.title && !fallbackTags.ContainsKey("artist") &&
                ((System.Collections.ArrayList)fallbackInfo["streams"]).Count == 1, "save without artwork or unavailable music metadata");
            Console.WriteLine("Metadata, filename, artwork, MP3 format, and duplicate checks passed.");
        }

        private static Dictionary<string, object> Probe(string root, string file)
        {
            var start = new ProcessStartInfo(Path.Combine(root, "tools", "ffprobe.exe"),
                "-v error -show_streams -show_format -of json " + Audio.Quote(file))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var process = Process.Start(start))
            {
                string json = process.StandardOutput.ReadToEnd();
                string errors = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new IOException("ffprobe failed: " + errors);
                return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            }
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (var descendant in Descendants(child))
                    yield return descendant;
            }
        }

        private static void CheckAutoOpenFooter(string root)
        {
            string data = Path.Combine(root, "Mock Auto-open");
            string shortcut = Path.Combine(root, "Mock Startup.lnk");
            var audio = new Audio(root);
            var autoOpen = new AutoOpen(data, shortcut);
            using (var window = new AudioWindow(audio, autoOpen))
            {
                var controls = Descendants(window).ToArray();
                var toggle = controls.OfType<CheckBox>().Single();
                var update = controls.OfType<Button>().Single(button => button.Text == UiText.Get(Phrase.AppUpdate, false));
                var footer = (TableLayoutPanel)update.Parent;
                Check(toggle.Parent == footer && footer.GetColumn(toggle) == footer.GetColumn(update) + 1,
                    "auto-open toggle is next to Update");
                Check(!toggle.Checked && toggle.Text == UiText.Get(Phrase.AutoOpen, false),
                    "auto-open is unchecked with no startup registration");
            }

            Directory.CreateDirectory(data);
            File.WriteAllText(Path.Combine(data, "drive.txt"), "Test registration");
            File.WriteAllText(shortcut, "Test shortcut");
            using (var window = new AudioWindow(audio, autoOpen, true))
            {
                var toggle = Descendants(window).OfType<CheckBox>().Single();
                Check(toggle.Checked && toggle.Text == UiText.Get(Phrase.AutoOpen, true),
                    "existing startup registration is shown as checked in English");
            }
        }

        private static void CheckUpdater(string root)
        {
            CheckMusicLayout(root);
            AppUpdate.ConfigureTls();
            Check((int)System.Net.ServicePointManager.SecurityProtocol == 3072,
                "use TLS 1.2 for GitHub requests");
            const string asset = "https://github.com/zWarMob/fat-yt-drive/releases/download/v2.0.0/Yt-Usb.exe";
            string legacyAsset = "https://github.com/zWarMob/fat-yt-drive/releases/download/v2.0.0/Save-YouTube-Audio.exe";
            string release = "{\"tag_name\":\"v2.0.0\",\"assets\":[{\"name\":\"Save-YouTube-Audio.exe\",\"browser_download_url\":\"" +
                legacyAsset + "\",\"size\":100,\"digest\":\"sha256:" + new string('a', 64) +
                "\"},{\"name\":\"Yt-Usb.exe\",\"browser_download_url\":\"" + asset +
                "\",\"size\":100,\"digest\":\"sha256:" + new string('a', 64) + "\"}]}";
            var update = AppUpdate.ReadRelease(release, new Version(1, 0, 0));
            Check(update.Version == new Version(2, 0, 0) && update.Download.AbsoluteUri == asset, "select the newer release asset");
            Check(AppUpdate.ReadRelease(release, new Version(2, 0, 0)) == null, "skip installed versions");
            string legacyRelease = "{\"tag_name\":\"v2.0.0\",\"assets\":[{\"name\":\"Save-YouTube-Audio.exe\",\"browser_download_url\":\"" +
                legacyAsset + "\",\"size\":100,\"digest\":\"sha256:" + new string('a', 64) + "\"}]}";
            Check(AppUpdate.ReadRelease(legacyRelease, new Version(1, 0, 0)).Download.AbsoluteUri == legacyAsset,
                "support updates from releases with the previous app filename");
            try
            {
                AppUpdate.ReadRelease(release.Replace("sha256:", ""), new Version(1, 0, 0));
                throw new Exception("Expected an unverified asset to be rejected");
            }
            catch (IOException) { }
            Check(!AppUpdate.TrustedDownloadHost(new Uri("http://github.com/")) &&
                !AppUpdate.TrustedDownloadHost(new Uri("https://github.com.example.org/")), "reject unsafe download redirects");

            string app = Path.Combine(root, "Mock app");
            string staged = Path.Combine(root, "Mock download");
            string backup = Path.Combine(root, "Mock backup");
            File.WriteAllText(app, "original");
            File.WriteAllText(staged, "update");
            try
            {
                AppUpdate.SwapFiles(app, staged, backup, delegate { throw new IOException("Windows blocked the launch"); });
                throw new Exception("Expected the launch to fail");
            }
            catch (IOException)
            {
                Check(File.ReadAllText(app) == "original" && File.ReadAllText(staged) == "update" && !File.Exists(backup),
                    "restore the original app if launch fails");
            }
            AppUpdate.SwapFiles(app, staged, backup, delegate
            {
                Check(File.ReadAllText(app) == "update" && File.ReadAllText(backup) == "original",
                    "retain the original until restarting the updated app");
            });
            Check(!File.Exists(backup), "remove the backup after successful restart");
        }

        private static void CheckMusicLayout(string appRoot)
        {
            string usbRoot = Directory.GetParent(Path.GetFullPath(appRoot)).FullName;
            Check(new Audio(appRoot).Music == Path.Combine(usbRoot, "Music"),
                "store music at the USB root beside the app folder");
            string driveRoot = Path.GetPathRoot(appRoot);
            Check(new Audio(driveRoot).Music == Path.Combine(driveRoot, "Music"),
                "keep working when the app is installed at the USB root");
        }

        private static void Check(bool success, string description)
        {
            if (!success)
                throw new Exception("Failed: " + description);
        }
    }
}
