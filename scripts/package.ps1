param(
    [Parameter(Mandatory)][string]$FfmpegBinary,
    [Parameter(Mandatory)][string]$FfmpegSourceArchive,
    [Parameter(Mandatory)][string]$FfmpegLicense,
    [string]$FfmpegNotice,
    [string]$FfmpegBuildRecipe,
    [string]$FfmpegBuildConfiguration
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
$userDotnet = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
$dotnet = if (Test-Path -LiteralPath $userDotnet) { $userDotnet } else { 'dotnet' }
& $dotnet publish (Join-Path $projectRoot 'src/Inklapse.Desktop/Inklapse.Desktop.csproj') -c Release -r $runtime --self-contained true -o $output
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
New-Item -ItemType Directory -Force (Join-Path $output 'tools'), (Join-Path $output 'licenses') | Out-Null
Copy-Item -LiteralPath $binary -Destination (Join-Path $output "tools/$encoderName")
Copy-Item -LiteralPath $source -Destination (Join-Path $output 'licenses/')
Copy-Item -LiteralPath $license -Destination (Join-Path $output 'licenses/FFmpeg-LICENSE.txt')
if ($FfmpegNotice) { Copy-Item -LiteralPath $FfmpegNotice -Destination (Join-Path $output 'licenses/FFmpeg-NOTICE.txt') }
if ($FfmpegBuildRecipe) { Copy-Item -LiteralPath $FfmpegBuildRecipe -Destination (Join-Path $output 'licenses/') }
if ($FfmpegBuildConfiguration) { Copy-Item -LiteralPath $FfmpegBuildConfiguration -Destination (Join-Path $output 'licenses/FFmpeg-buildconf.txt') }
Write-Host "Packaged $output with FFmpeg, supplied source archive, and license."
