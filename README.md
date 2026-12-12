# Yt Usb

Save audio from individual YouTube videos to a USB drive for playback in your
car. Preview the video, choose a filename, and save.

> Only download audio you own or have permission to use. Follow YouTube's terms
> and the laws that apply to you.

## Set up

On a 64-bit Windows 10 or 11 PC with internet access:

1. Download **Yt-Usb-Portable.zip** from [Releases](https://github.com/zWarMob/fat-yt-drive/releases/latest).
2. Open the ZIP and copy the `fat-yt-drive` folder to the top level of your USB drive.
3. Open `fat-yt-drive` and run **Yt-Usb.exe**. No separate tools are needed.

The app creates `Music` at the USB drive's top level when you save a track:

```text
USB drive/
├── Music/
└── fat-yt-drive/
    ├── Yt-Usb.exe
    └── tools/  (yt-dlp.exe, ffmpeg.exe, ffprobe.exe, deno.exe)
```

When moving an existing setup, keep `Music` at the USB drive's top level. If
Auto-open is enabled, turn it off and re-enable it after moving the app folder.

## Use

1. Open **Yt-Usb.exe**. The app starts in Bulgarian; click the globe to switch to English.
2. Copy a link to one YouTube video or Short. Playlists and channels are not supported.
3. Check the preview, choose a filename, and save. Tracks appear in the root `Music` folder.
4. Close the app and safely eject the USB drive before using it in your car.

## Audio

Saved files are **stereo MP3, 44.1 kHz, 192 kbps**. The app adds available music
tags and embeds cover art when available. Actual quality depends on YouTube's
source audio; encoding at 192 kbps cannot improve a lower-quality source.
