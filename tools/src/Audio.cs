using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace UsbAudio
{
    sealed class Preview
    {
        public string id { get; set; }
        public string title { get; set; }
        public string artist { get; set; }
        public string track { get; set; }
        public string album { get; set; }
        public Image Thumbnail { get; set; }
        public byte[] Cover { get; set; }
    }

    sealed class Audio
    {
        private const string IdPattern = "[A-Za-z0-9_-]{11}";
        private const int BaseNameLimit = 100;
        private readonly string tools;
        public readonly string Music;

        public Audio(string root)
        {
            string appRoot = Path.GetFullPath(root);
            var usbRoot = Directory.GetParent(appRoot);
            tools = Path.Combine(appRoot, "tools");
            Music = Path.Combine(usbRoot == null ? appRoot : usbRoot.FullName, "Music");
        }

        public static string VideoId(string link)
        {
            Uri uri;
            if (!Uri.TryCreate(link.Trim(), UriKind.Absolute, out uri) ||
                (uri.Scheme != "https" && uri.Scheme != "http"))
                return null;

            Match match;
            switch (uri.Host)
            {
                case "youtu.be":
                    match = Regex.Match(uri.AbsolutePath, "^/(" + IdPattern + ")/?$");
                    break;
                case "youtube.com":
                case "www.youtube.com":
                case "m.youtube.com":
                case "music.youtube.com":
                    match = uri.AbsolutePath == "/watch"
                        ? Regex.Match(uri.Query, @"[?&]v=(" + IdPattern + ")(?:&|$)")
                        : Regex.Match(uri.AbsolutePath, "^/(?:shorts|live|embed)/(" + IdPattern + ")/?$");
                    break;
                default:
                    return null;
            }
            return match.Success ? match.Groups[1].Value : null;
        }

        public static string DefaultName(Preview preview)
        {
            var name = new StringBuilder();
            string title = !string.IsNullOrWhiteSpace(preview.artist) && !string.IsNullOrWhiteSpace(preview.track)
                ? preview.artist + " - " + preview.track : preview.title;
            foreach (char c in title)
            {
                name.Append(!char.IsControl(c) && !Path.GetInvalidFileNameChars().Contains(c) ? c : ' ');
            }
            string value = Regex.Replace(name.ToString(), @" +", " ").Trim(' ', '.');
            value = value.Substring(0, Math.Min(value.Length, BaseNameLimit)).TrimEnd(' ', '.');
            return ValidName(value) ? value : "YouTube audio " + preview.id;
        }

        public static string FileName(string input)
        {
            string name = input.Trim();
            if (name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            return ValidName(name) ? name + ".mp3" : null;
        }

        private static bool ValidName(string name)
        {
            return name.Length > 0 && name.Length <= BaseNameLimit && !name.EndsWith(".") && !name.EndsWith(" ") &&
                name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
                !Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9\u00B9\u00B2\u00B3]|LPT[1-9\u00B9\u00B2\u00B3]) *(?:\.|$)",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        public Preview GetPreview(string id)
        {
            return InTempDirectory(delegate(string temp)
            {
                string json = YtDlp(id, "--no-simulate", "--skip-download", "--write-thumbnail",
                    "--convert-thumbnails", "jpg", "--paths", temp, "--output", "preview.%(ext)s",
                    "--print", "%(.{id,title,artist,track,album})j");
                var preview = new JavaScriptSerializer().Deserialize<Preview>(json);
                if (preview == null || preview.id != id || string.IsNullOrWhiteSpace(preview.title))
                    throw new IOException("YouTube did not return a title for this video.");

                string thumbnail = Path.Combine(temp, "preview.jpg");
                if (File.Exists(thumbnail))
                {
                    preview.Cover = File.ReadAllBytes(thumbnail);
                    using (var original = Image.FromFile(thumbnail))
                        preview.Thumbnail = new Bitmap(original);
                }
                return preview;
            });
        }

        private FileInfo[] MusicFiles()
        {
            try
            {
                return new DirectoryInfo(Music).GetFiles("*.mp3")
                    .Where(file => file.Extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase)).ToArray();
            }
            catch (DirectoryNotFoundException)
            {
                return new FileInfo[0];
            }
        }

        public string[] SavedTracks()
        {
            return MusicFiles().OrderByDescending(file => file.LastWriteTimeUtc)
                .ThenBy(file => file.Name, StringComparer.OrdinalIgnoreCase).Select(file => file.Name).ToArray();
        }

        public string FindSaved(string id)
        {
            foreach (var file in MusicFiles())
            {
                string taggedId = ReadVideoTag(file.FullName);
                if (taggedId == id || (taggedId == null &&
                    Path.GetFileNameWithoutExtension(file.Name).EndsWith("-" + id, StringComparison.Ordinal)))
                    return file.FullName;
            }
            return null;
        }

        public string Save(Preview preview, string fileName)
        {
            string id = preview.id;
            Directory.CreateDirectory(Music);
            string existing = FindSaved(id);
            if (existing != null)
                return existing;

            string destination = Path.Combine(Music, fileName);
            if (File.Exists(destination))
                throw new IOException("That filename is already in Music. Choose another filename.");

            return InTempDirectory(delegate(string temp)
            {
                string source = YtDlp(id, "--no-simulate", "--paths", temp, "--output", "source.%(ext)s",
                    "--print", "after_move:filepath").TrimEnd('\r', '\n');
                if (!File.Exists(source))
                    throw new IOException("The downloader did not produce an audio file.");
                string cover = null;
                if (preview.Cover != null)
                {
                    cover = Path.Combine(temp, "cover.jpg");
                    File.WriteAllBytes(cover, preview.Cover);
                }
                return Encode(source, destination, preview, cover);
            });
        }

        internal string Encode(string source, string destination, Preview preview, string cover)
        {
            // Write a non-playable staging file on the same volume so the final rename never overwrites a song.
            string stage = Path.Combine(Music, "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                var args = new System.Collections.Generic.List<string>
                {
                    "-nostdin", "-hide_banner", "-loglevel", "error", "-n", "-i", source
                };
                if (cover != null)
                    args.AddRange(new[] { "-i", cover });
                args.AddRange(new[] { "-map", "0:a:0" });
                if (cover != null)
                    args.AddRange(new[] { "-map", "1:v:0", "-c:v", "mjpeg", "-vf",
                        "scale=w='min(600,iw)':h='min(600,ih)':force_original_aspect_ratio=decrease",
                        "-disposition:v:0", "attached_pic", "-metadata:s:v:0", "title=Album cover",
                        "-metadata:s:v:0", "comment=Cover (front)" });
                args.AddRange(new[] { "-map_metadata", "-1", "-map_chapters", "-1", "-c:a", "libmp3lame",
                    "-b:a", "192k", "-ar", "44100", "-ac", "2", "-id3v2_version", "3",
                    "-metadata", "youtube_video_id=" + preview.id });
                AddMetadata(args, "title", string.IsNullOrWhiteSpace(preview.track) ? preview.title : preview.track);
                AddMetadata(args, "artist", preview.artist);
                AddMetadata(args, "album", preview.album);
                args.AddRange(new[] { "-f", "mp3", stage });
                Run(Tool("ffmpeg.exe"), args.ToArray());
                File.Move(stage, destination);
                return destination;
            }
            finally
            {
                if (File.Exists(stage))
                    File.Delete(stage);
            }
        }

        private static void AddMetadata(System.Collections.Generic.List<string> args, string name, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                args.AddRange(new[] { "-metadata", name + "=" + value.Replace("\0", "") });
        }

        private static string ReadVideoTag(string file)
        {
            const string prefix = "\0youtube_video_id\0";
            using (var reader = new BinaryReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
            {
                var header = reader.ReadBytes(10);
                if (header.Length != 10 || header[0] != 'I' || header[1] != 'D' || header[2] != '3' ||
                    header[3] != 3 || header[5] != 0)
                    return null;

                // FFmpeg writes an ID3v2.3 TXXX frame with a Latin-1 description and value.
                long end = Math.Min(reader.BaseStream.Length, 10L + (header[6] << 21 | header[7] << 14 | header[8] << 7 | header[9]));
                while (reader.BaseStream.Position + 10 <= end)
                {
                    var frame = reader.ReadBytes(10);
                    uint length = (uint)(frame[4] << 24 | frame[5] << 16 | frame[6] << 8 | frame[7]);
                    if (frame[0] == 0 || reader.BaseStream.Position + length > end)
                        break;
                    if (frame[0] == 'T' && frame[1] == 'X' && frame[2] == 'X' && frame[3] == 'X' && length == prefix.Length + 12)
                    {
                        string value = Encoding.ASCII.GetString(reader.ReadBytes((int)length));
                        if (Regex.IsMatch(value, "^" + prefix + "(" + IdPattern + ")\0$"))
                            return value.Substring(prefix.Length, 11);
                    }
                    else
                        reader.BaseStream.Seek(length, SeekOrigin.Current);
                }
            }
            return null;
        }

        public void Update()
        {
            Run(Tool("yt-dlp.exe"), "--ignore-config", "--update");
        }

        private string YtDlp(string id, params string[] options)
        {
            var common = new[]
            {
                "--ignore-config", "--no-cache-dir", "--no-playlist", "--no-overwrites",
                "--encoding", "utf-8", "--socket-timeout", "15", "--retries", "2", "--extractor-retries", "1",
                "--js-runtimes", "deno:" + Tool("deno.exe"), "--ffmpeg-location", tools,
                "--format", "bestaudio[acodec=opus]/bestaudio[acodec^=mp4a]/bestaudio/best"
            };
            return Run(Tool("yt-dlp.exe"), common.Concat(options)
                .Concat(new[] { "--", "https://www.youtube.com/watch?v=" + id }).ToArray());
        }

        private string Tool(string name)
        {
            string path = Path.Combine(tools, name);
            if (!File.Exists(path))
                throw new FileNotFoundException(name + " is missing from the tools folder. See README.md.", path);
            return path;
        }

        private static T InTempDirectory<T>(Func<string, T> action)
        {
            string temp = Path.Combine(Path.GetTempPath(), "usb-audio-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try { return action(temp); }
            finally { Directory.Delete(temp, true); }
        }

        internal static string Quote(string arg)
        {
            return "\"" + Regex.Replace(arg, @"(\\*)(""|$)", match =>
                match.Groups[1].Value + match.Groups[1].Value + (match.Groups[2].Success && match.Groups[2].Value == "\"" ? "\\\"" : "")) + "\"";
        }

        private static string Run(string executable, params string[] args)
        {
            var start = new ProcessStartInfo(executable, string.Join(" ", args.Select(Quote)))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            using (var process = Process.Start(start))
            {
                var errors = process.StandardError.ReadToEndAsync();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    string detail = errors.GetAwaiter().GetResult().Trim();
                    if (detail.Length == 0)
                        detail = output.Trim();
                    throw new IOException(Path.GetFileName(executable) + " (exit " + process.ExitCode + ")\r\n" + detail);
                }
                errors.GetAwaiter().GetResult();
                return output;
            }
        }
    }
}
