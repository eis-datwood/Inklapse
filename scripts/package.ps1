param(
    [Parameter(Mandatory)][string]$FfmpegBinary,
    [Parameter(Mandatory)][string]$FfmpegSourceArchive,
    [Parameter(Mandatory)][string]$FfmpegLicense
)
$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$binary = (Resolve-Path -LiteralPath $FfmpegBinary).Path
$source = (Resolve-Path -LiteralPath $FfmpegSourceArchive).Path
$license = (Resolve-Path -LiteralPath $FfmpegLicense).Path
$runtime = if ($IsWindows -or $env:OS -eq 'Windows_NT') { 'win-x64' } elseif ($IsMacOS) { 'osx-x64' } else { 'linux-x64' }
$encoderName = if ($runtime -eq 'win-x64') { 'ffmpeg.exe' } else { 'ffmpeg' }
if ([IO.Path]::GetFileName($binary) -ne $encoderName) { throw "Expected $encoderName" }
$output = Join-Path $projectRoot "artifacts/publish/$runtime"
& (Join-Path $env:USERPROFILE '.dotnet/dotnet.exe') publish (Join-Path $projectRoot 'src/Inklapse.Desktop/Inklapse.Desktop.csproj') -c Release -r $runtime --self-contained true -o $output
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
New-Item -ItemType Directory -Force (Join-Path $output 'tools'), (Join-Path $output 'licenses') | Out-Null
Copy-Item -LiteralPath $binary -Destination (Join-Path $output "tools/$encoderName")
Copy-Item -LiteralPath $source -Destination (Join-Path $output 'licenses/')
Copy-Item -LiteralPath $license -Destination (Join-Path $output 'licenses/FFmpeg-LICENSE.txt')
Write-Host "Packaged $output with FFmpeg and its corresponding source and license."
