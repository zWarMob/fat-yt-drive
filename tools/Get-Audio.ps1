$ErrorActionPreference = 'Stop'

$link = (Read-Host 'Paste a YouTube video link, type U to update yt-dlp, or press Enter to exit').Trim()
if (-not $link) {
    exit 0
}

$ytDlp = Join-Path $PSScriptRoot 'yt-dlp.exe'
if (-not (Test-Path -LiteralPath $ytDlp -PathType Leaf)) {
    throw "Missing $ytDlp. See README.md for the download source."
}

if ($link -eq 'u') {
    & $ytDlp --ignore-config --update
    exit $LASTEXITCODE
}

$videoId = $null
$uri = $null
if ([Uri]::TryCreate($link, [UriKind]::Absolute, [ref]$uri) -and $uri.Scheme -in @('http', 'https')) {
    if ($uri.Host -eq 'youtu.be' -and $uri.AbsolutePath -cmatch '^/([A-Za-z0-9_-]{11})/?$') {
        $videoId = $Matches[1]
    } elseif ($uri.Host -in @('youtube.com', 'www.youtube.com', 'm.youtube.com', 'music.youtube.com')) {
        if ($uri.AbsolutePath -eq '/watch' -and $uri.Query -cmatch '[?&]v=([A-Za-z0-9_-]{11})(?:&|$)') {
            $videoId = $Matches[1]
        } elseif ($uri.AbsolutePath -cmatch '^/(?:shorts|live|embed)/([A-Za-z0-9_-]{11})/?$') {
            $videoId = $Matches[1]
        }
    }
}

if (-not $videoId) {
    Write-Host 'Use a full YouTube link to one video or Short. Playlist and channel links are not supported.' -ForegroundColor Red
    exit 1
}

foreach ($name in @('ffmpeg.exe', 'ffprobe.exe', 'deno.exe')) {
    $tool = Join-Path $PSScriptRoot $name
    if (-not (Test-Path -LiteralPath $tool -PathType Leaf)) {
        throw "Missing $tool. See README.md for the download source."
    }
}

$appRoot = Split-Path -Parent $PSScriptRoot
$usbRoot = [IO.Directory]::GetParent($appRoot)
if ($null -eq $usbRoot) {
    $usbRoot = Get-Item -LiteralPath $appRoot
}
$musicDir = Join-Path $usbRoot.FullName 'Music'
New-Item -ItemType Directory -Path $musicDir -Force | Out-Null
$deno = Join-Path $PSScriptRoot 'deno.exe'
$options = @(
    '--ignore-config'
    '--no-cache-dir'
    '--no-playlist'
    '--no-overwrites'
    '--restrict-filenames'
    '--ffmpeg-location', $PSScriptRoot
    '--js-runtimes', "deno:$deno"
    '--paths', $musicDir
    '--output', '%(title).100s-%(id)s.%(ext)s'
    '--format', 'bestaudio/best'
    '--extract-audio'
    '--audio-format', 'mp3'
    '--audio-quality', '192K'
    '--postprocessor-args', 'ExtractAudio+ffmpeg_o:-ac 2 -ar 44100 -id3v2_version 3'
    '--', "https://www.youtube.com/watch?v=$videoId"
)

& $ytDlp @options
$result = $LASTEXITCODE
if ($result -ne 0) {
    Write-Host 'Download or conversion failed. See the error above. If YouTube changed, try U from the launcher, then retry.' -ForegroundColor Red
    exit $result
}

Write-Host "Done. MP3 folder: $musicDir"
