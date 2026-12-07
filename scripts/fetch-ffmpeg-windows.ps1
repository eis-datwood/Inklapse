param([string]$Destination = (Join-Path $PSScriptRoot '../artifacts/ffmpeg-input'))

$ErrorActionPreference = 'Stop'
$release = 'autobuild-2026-12-06-12-40'
$asset = 'ffmpeg-n9.1-12-g79619c55e3-win64-gpl-9.1.zip'
$expectedHash = '35473277863e36e2b9f4097d17fa8b461dd2a409261cf73718c5e002fdccc7b9'
$ffmpegCommit = '79619c55e3882426a7e511c5e41186c4ba3b2e12'
$destinationPath = [IO.Path]::GetFullPath($Destination)
New-Item -ItemType Directory -Force -Path $destinationPath | Out-Null
$archive = Join-Path $destinationPath $asset
if (-not (Test-Path -LiteralPath $archive)) {
    gh release download $release --repo FFmpeg-Builds/FFmpeg-Builds --pattern $asset --dir $destinationPath
    if ($LASTEXITCODE -ne 0) { throw 'Could not download FFmpeg.' }
}
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $expectedHash) {
    throw 'FFmpeg archive SHA-256 does not match the pinned release.'
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    foreach ($entryName in @('bin/ffmpeg.exe', 'LICENSE.txt')) {
        $entry = $zip.Entries | Where-Object { $_.FullName.EndsWith('/' + $entryName, [StringComparison]::Ordinal) } | Select-Object -First 1
        if ($null -eq $entry) { throw "FFmpeg archive is missing $entryName" }
        $targetName = if ($entryName -eq 'LICENSE.txt') { 'FFmpeg-LICENSE.txt' } else { 'ffmpeg.exe' }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $destinationPath $targetName), $true)
    }
}
finally { $zip.Dispose() }

$sourceArchive = Join-Path $destinationPath "FFmpeg-$ffmpegCommit-source.zip"
if (-not (Test-Path -LiteralPath $sourceArchive)) {
    Invoke-WebRequest -Uri "https://api.github.com/repos/FFmpeg/FFmpeg/zipball/$ffmpegCommit" -OutFile $sourceArchive
}
$notice = @"
This package includes an unmodified GPL-licensed FFmpeg executable from:
https://github.com/FFmpeg-Builds/FFmpeg-Builds/releases/tag/$release
Binary archive: $asset
SHA-256: $expectedHash
FFmpeg source revision: https://github.com/FFmpeg/FFmpeg/commit/$ffmpegCommit
Build scripts: https://github.com/FFmpeg-Builds/FFmpeg-Builds/tree/$release
The included FFmpeg-LICENSE.txt is from the binary archive. The included
FFmpeg source ZIP covers FFmpeg itself. External library sources and build
inputs must be reviewed and supplied before a public Inklapse release.
"@
Set-Content -LiteralPath (Join-Path $destinationPath 'FFmpeg-NOTICE.txt') -Value $notice
Write-Host "Verified FFmpeg in $destinationPath"
