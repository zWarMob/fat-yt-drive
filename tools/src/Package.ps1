param(
    [Parameter(Mandatory = $true)]
    [string] $OutputPath
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$app = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'Yt Usb.exe'
if (-not (Test-Path -LiteralPath $app -PathType Leaf)) {
    throw 'Build the app with tools\src\Build.cmd before creating the package.'
}
$output = [IO.Path]::GetFullPath($OutputPath)
if (Test-Path -LiteralPath $output) {
    throw "Package already exists: $output"
}

$scratch = Join-Path ([IO.Path]::GetTempPath()) ('yt-usb-package-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $scratch | Out-Null
try {
    $staging = Join-Path $scratch 'staging'
    $folder = Join-Path $staging 'fat-yt-drive'
    $tools = Join-Path $folder 'tools'
    $licenses = Join-Path $folder 'licenses'
    New-Item -ItemType Directory -Path $tools, $licenses -Force | Out-Null
    Copy-Item -LiteralPath $app -Destination (Join-Path $folder 'Yt-Usb.exe')
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'THIRD-PARTY-NOTICES.txt') -Destination $licenses

    function Download-Verified([string] $Url, [string] $Path, [string] $Sha256) {
        Invoke-WebRequest -Uri $Url -OutFile $Path
        if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ine $Sha256) {
            throw "Checksum mismatch for $Url"
        }
    }

    Download-Verified 'https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.06/yt-dlp.exe' `
        (Join-Path $tools 'yt-dlp.exe') 'ac8abef21e2c2a6a341cff7969b05497aad40390b22beb5ab1bd1cdcf8792df5'
    Download-Verified 'https://raw.githubusercontent.com/yt-dlp/yt-dlp/2026.12.06/LICENSE' `
        (Join-Path $licenses 'yt-dlp-LICENSE.txt') '7e12e5df4bae12cb21581ba157ced20e1986a0508dd10d0e8a4ab9a4cf94e85c'
    Download-Verified 'https://raw.githubusercontent.com/yt-dlp/yt-dlp/2026.12.06/THIRD_PARTY_LICENSES.txt' `
        (Join-Path $licenses 'yt-dlp-THIRD-PARTY-LICENSES.txt') '510233b06ab5222b087d3384ac82ee3f369fde9991fb71e08175d88b72383584'
    Download-Verified 'https://raw.githubusercontent.com/denoland/deno/v2.9.9/LICENSE.md' `
        (Join-Path $licenses 'deno-LICENSE.txt') 'f62497fffecc0852960c8d3e6934b9db86d16396e9b604072e923892cae3a588'
    $deno = Join-Path $scratch 'deno.zip'
    Download-Verified 'https://github.com/denoland/deno/releases/download/v2.9.9/deno-x86_64-pc-windows-msvc.zip' `
        $deno 'efdeb5d780faba02b4af2dddaaae6b360c188f97f0e43774df56e0240b7aeade'
    $ffmpeg = Join-Path $scratch 'ffmpeg.zip'
    Download-Verified 'https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip' `
        $ffmpeg 'b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd'

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    function Extract-Entry([string] $Archive, [string] $EntryName, [string] $Destination) {
        $zip = [IO.Compression.ZipFile]::OpenRead($Archive)
        try {
            $entry = $zip.GetEntry($EntryName)
            if (-not $entry) { throw "Missing $EntryName in $Archive" }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $Destination)
        }
        finally { $zip.Dispose() }
    }
    Extract-Entry $deno 'deno.exe' (Join-Path $tools 'deno.exe')
    foreach ($name in @('ffmpeg.exe', 'ffprobe.exe')) {
        Extract-Entry $ffmpeg "ffmpeg-9.1-essentials_build/bin/$name" (Join-Path $tools $name)
    }
    Extract-Entry $ffmpeg 'ffmpeg-9.1-essentials_build/LICENSE' (Join-Path $licenses 'FFmpeg-LICENSE.txt')
    Extract-Entry $ffmpeg 'ffmpeg-9.1-essentials_build/README.txt' (Join-Path $licenses 'FFmpeg-README.txt')

    $archive = [IO.Compression.ZipFile]::Open($output, [IO.Compression.ZipArchiveMode]::Create)
    try {
        Get-ChildItem -LiteralPath $staging -File -Recurse | ForEach-Object {
            $entryName = $_.FullName.Substring($staging.Length + 1).Replace('\', '/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, $_.FullName, $entryName, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    }
    finally { $archive.Dispose() }
}
finally {
    Remove-Item -LiteralPath $scratch -Recurse -Force
}
