Save YouTube Audio for your car
==============================

Бързо начало (Windows 10 или 11, 64-битов)
-----------------------------------------

1. Отворете „Save YouTube Audio.exe“ от флашката.
2. В YouTube изберете „Споделяне“, после „Копиране“. В приложението
   натиснете „Постави връзка“. Прегледът се зарежда автоматично.
3. Променете името, ако искате, и натиснете „Запази на флашката“.
   Запазените MP3 файлове са вдясно, с най-новите най-отгоре.
4. Затворете приложението и извадете флашката безопасно.
   В колата изберете USB като източник на звук.

Бутонът с глобус долу вляво сменя езика. До него има бутон „Обнови“
и отметка „Автоотваряне на този компютър“. Сложете отметката и потвърдете,
ако искате приложението да се отваря при включване на флашката.

English
-------

On a 64-bit Windows 10 or 11 PC with internet access:

1. Open this folder on the flash drive and double-click "Save YouTube Audio.exe".
2. The app starts in Bulgarian. To use English, click the globe at bottom left.
   In YouTube, choose Share, then Copy. In the app, click Paste link or paste into
   the link box. The preview loads automatically.
3. Check the picture and title. Change the MP3 filename if you like,
   then click Save to flash drive. You can paste another link afterwards.
   The list on the right shows saved MP3s, newest first.
4. Close the app before safely ejecting the drive. In the car, select USB as the
   audio source. Browse to Music if your car does not scan it automatically.

Only download audio you own or have permission to download.

The drive is already FAT32. The Music folder contains stereo MP3s at 44.1 kHz
and 192 kbps. When YouTube provides artist, track and album information,
the app adds it as MP3 tags and suggests "artist - track" as the filename
when both artist and track are known. Otherwise it uses the video title.
The video's thumbnail is embedded as JPEG cover art when available; the
car's player determines whether artwork is displayed. Existing MP3s are not
modified. The app recognizes a video it has already saved in that folder
even if you rename the MP3. It never replaces an existing song with another
video. If your car does not find songs in subfolders, try copying an MP3 to
the top level of the flash drive.

Optional: open automatically on this PC
---------------------------------------

From the app on the flash drive, check Auto-open on this PC next to Update
and confirm. A small helper starts with your Windows account and opens the app
when this particular drive is inserted. It does not download anything by
itself. Nothing changes for other Windows accounts or computers.

To undo it, uncheck Auto-open on this PC and confirm.
If you move or manually replace the app, turn auto-open off and set it up
again. After an in-app update, you may also need to do this on other PCs.

Updating the app
----------------

Click Update next to the globe to check GitHub for a new version. If one is
available, confirm to install it and reopen the app. Keep the flash drive
plugged in until it reopens. This only updates the app; it does not touch
Music or replace the media tools. The repository and release must be public
for this button to work without a GitHub login.

If the flash drive was unplugged mid-update and the app is missing, copy
tools\.app-update\previous.exe back beside this README as
Save YouTube Audio.exe. A failed launch normally restores the previous
version automatically. Do not remove the backup until the app opens normally.

Troubleshooting
---------------

Some Windows PCs block newly built apps. Ask the PC administrator to approve
the app if needed. The original "YouTube to MP3.cmd" is also available for
basic downloads without the graphical preview or auto-open setup.

If a video stops downloading, choose Options > Update downloader, then retry
the link. Playlist and channel links are not supported. Private, restricted,
or unavailable videos may fail.

Keep the tools folder with the app. No installation or administrator
access is needed. If a tool is missing, restore the Windows x64 executable
to tools from these release pages:

  yt-dlp.exe: https://github.com/yt-dlp/yt-dlp/releases/latest
  ffmpeg.exe and ffprobe.exe (essentials ZIP):
    https://github.com/GyanD/codexffmpeg/releases/latest
  deno.exe (deno-x86_64-pc-windows-msvc.zip):
    https://github.com/denoland/deno/releases/latest

Building and publishing
-----------------------

The Git repository contains source, not downloaded songs or binaries.
For a fresh checkout, put the tools listed above in tools and run
tools\src\Build.cmd on 64-bit Windows. The build uses the Windows .NET
Framework compiler and writes Save YouTube Audio.exe beside this README.

To publish a new app version, update CurrentVersion in tools\src\AppUpdate.cs,
commit, then push a matching tag such as v1.0.5. GitHub Actions builds the
app and publishes Save-YouTube-Audio.exe as a release asset. The in-app
updater checks GitHub's SHA-256 digest and only installs a newer version.
If the tag has no release, run "Publish Windows release" from the repository's
Actions tab and enter the existing tag.
If an administrator requires signed or approved apps, publishing a release
does not override that restriction.
