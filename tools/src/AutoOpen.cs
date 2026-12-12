using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

namespace UsbAudio
{
    sealed class AutoOpen
    {
        private readonly string dataFolder;
        private readonly string shortcut;
        private string Settings { get { return Path.Combine(dataFolder, "drive.txt"); } }
        // Keep this path stable so existing auto-open registrations survive the app rename.
        private string Helper { get { return Path.Combine(dataFolder, "Save YouTube Audio.exe"); } }
        public bool Enabled { get { return File.Exists(shortcut) && File.Exists(Settings); } }

        public AutoOpen() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "UsbAudioAutoOpen"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "USB Audio Auto-Open.lnk"))
        {
        }

        internal AutoOpen(string dataFolder, string shortcut)
        {
            this.dataFolder = dataFolder;
            this.shortcut = shortcut;
        }

        public void Enable(string app)
        {
            string root = Path.GetPathRoot(app);
            var drive = new DriveInfo(root);
            uint serial;
            if (!TrySerial(drive, out serial))
                throw new IOException("Auto-open can only be set up from a removable USB drive.");
            string digest = Hash(app);
            Directory.CreateDirectory(dataFolder);
            if (!File.Exists(Helper) || Hash(Helper) != digest)
                File.Copy(app, Helper, true);

            File.WriteAllLines(Settings, new[]
            {
                serial.ToString(CultureInfo.InvariantCulture), app.Substring(root.Length), digest, Guid.NewGuid().ToString("N")
            });
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(shortcut);
            link.TargetPath = Helper;
            link.Arguments = "--watch";
            link.WorkingDirectory = dataFolder;
            link.Description = "Open Yt Usb when the registered USB drive is connected";
            link.Save();
        }

        public void Start()
        {
            using (Process.Start(new ProcessStartInfo(Helper, "--watch") { UseShellExecute = false })) { }
        }

        public void Disable()
        {
            File.Delete(shortcut);
            File.Delete(Settings);
        }

        internal void UpdateRegistration(string app, string oldDigest, string newDigest)
        {
            if (!Enabled)
                return;
            var registration = File.ReadAllLines(Settings);
            if (registration.Length != 4 || registration[2] != oldDigest ||
                !string.Equals(FindRegisteredDrive(registration), app, StringComparison.OrdinalIgnoreCase))
                return;

            registration[2] = newDigest;
            string staged = Settings + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllLines(staged, registration);
                File.Replace(staged, Settings, null);
            }
            finally { File.Delete(staged); }
        }

        public void Watch()
        {
            if (!Enabled)
                return;
            string[] registration = File.ReadAllLines(Settings);
            if (registration.Length != 4)
                throw new IOException("Auto-open setup is incomplete. Turn Auto-open off and set it up again.");

            bool owns;
            string id = registration[3];
            using (var mutex = new Mutex(true, @"Local\UsbAudioAutoOpen-" + id, out owns))
            {
                if (!owns)
                    return;
                string current = null;
                while (Enabled && (registration = ReadRegistration(id)) != null)
                {
                    string found = FindRegisteredDrive(registration);
                    if (found != null && found != current)
                    {
                        if (Hash(found) != registration[2])
                            throw new IOException("The app on the USB drive changed. Open it manually, turn auto-open off, then set it up again.");
                        using (Process.Start(new ProcessStartInfo(found) { UseShellExecute = false })) { }
                    }
                    current = found;
                    Thread.Sleep(2000);
                }
            }
        }

        private string[] ReadRegistration(string id)
        {
            try
            {
                var lines = File.ReadAllLines(Settings);
                return lines.Length == 4 && lines[3] == id ? lines : null;
            }
            catch (FileNotFoundException)
            {
                return null;
            }
        }

        internal static string FindRegisteredDrive(string[] registration)
        {
            uint expected = uint.Parse(registration[0], CultureInfo.InvariantCulture);
            foreach (var drive in DriveInfo.GetDrives())
            {
                uint serial;
                if (TrySerial(drive, out serial) && serial == expected)
                {
                    string app = Path.Combine(drive.RootDirectory.FullName, registration[1]);
                    if (File.Exists(app))
                        return app;
                }
            }
            return null;
        }

        private static bool TrySerial(DriveInfo drive, out uint serial)
        {
            serial = 0;
            uint maxLength, flags;
            return drive.DriveType == DriveType.Removable &&
                GetVolumeInformation(drive.Name, IntPtr.Zero, 0, out serial, out maxLength, out flags, IntPtr.Zero, 0);
        }

        internal static string Hash(string path)
        {
            using (var algorithm = SHA256.Create())
            using (var file = File.OpenRead(path))
                return Convert.ToBase64String(algorithm.ComputeHash(file));
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetVolumeInformation(string root, IntPtr name, uint nameSize, out uint serial,
            out uint maxComponentLength, out uint flags, IntPtr fileSystem, uint fileSystemSize);
    }
}
