param([string]$PublishDirectory = (Join-Path $PSScriptRoot '../artifacts/publish/win-x64'))

$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$publishPath = (Resolve-Path -LiteralPath $PublishDirectory).Path
foreach ($relativePath in @('Inklapse.Desktop.exe', 'tools/ffmpeg.exe', 'licenses/FFmpeg-LICENSE.txt', 'licenses/FFmpeg-NOTICE.txt', 'licenses/FFmpeg-buildconf.txt')) {
    if (-not (Test-Path -LiteralPath (Join-Path $publishPath $relativePath))) {
        throw "Windows package is missing $relativePath. Run the FFmpeg fetch and package scripts first."
    }
}
if (@(Get-ChildItem -LiteralPath (Join-Path $publishPath 'licenses') -Filter 'FFmpeg-*-source.zip').Count -ne 1) {
    throw 'Windows package must include one FFmpeg source archive.'
}
if (@(Get-ChildItem -LiteralPath (Join-Path $publishPath 'licenses') -Filter 'FFmpeg-Builds-*-recipe.zip').Count -ne 1) {
    throw 'Windows package must include one FFmpeg build recipe archive.'
}

[xml]$appProject = Get-Content -LiteralPath (Join-Path $projectRoot 'src/Inklapse.Desktop/Inklapse.Desktop.csproj')
$version = $appProject.SelectSingleNode('//VersionPrefix').InnerText.Trim()
$suffixNode = $appProject.SelectSingleNode('//VersionSuffix')
$suffix = if ($suffixNode) { $suffixNode.InnerText.Trim() } else { '' }
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid MSI product version: $version" }
$releaseVersion = if ($suffix) { "$version-$suffix" } else { $version }
$parts = $version.Split('.')
$msiBuild = if ($suffix -match '^preview\.(\d+)$') { [int]$Matches[1] } elseif (-not $suffix) { 1000 } else { throw "Unsupported MSI version suffix: $suffix" }
$msiVersion = "$($parts[0]).$($parts[1]).$msiBuild"
$userDotnet = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
$dotnet = if (Test-Path -LiteralPath $userDotnet) { $userDotnet } else { 'dotnet' }
& $dotnet build (Join-Path $projectRoot 'installer/Inklapse.Installer.wixproj') -c Release "-p:PublishDir=$publishPath" "-p:AppVersion=$msiVersion"
if ($LASTEXITCODE -ne 0) { throw 'MSI build failed.' }
$builtMsi = Join-Path $projectRoot 'installer/bin/x64/Release/Inklapse.Installer.msi'
$outputDirectory = Join-Path $projectRoot 'artifacts/installer'
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null
$outputPath = Join-Path $outputDirectory "Inklapse-$releaseVersion-win-x64.msi"
Copy-Item -LiteralPath $builtMsi -Destination $outputPath -Force
Write-Host "Built $outputPath"
