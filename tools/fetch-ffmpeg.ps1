<#
.SYNOPSIS
    Lädt das gebündelte LGPL-ffmpeg (BtbN-Build) und legt es nach src/CctvTray.App/Tools/ffmpeg/.

.DESCRIPTION
    Die URL zeigt auf ein datiertes Release-Asset (kein "latest"); der SHA-256 ist gepinnt.
    Das ZIP und die entpackten Dateien liegen im Cache %LocalAppData%\CCTVTray-dev\ffmpeg\<sha>,
    damit mehrere Worktrees nur einmal laden. Das Skript ist idempotent: Stimmt der Zielordner
    schon mit dem Stand im Cache überein, passiert nichts.

    Zum Anheben der Version -Url und -Sha256 übergeben bzw. die Standardwerte und VERSIONS.md anpassen.
#>
[CmdletBinding()]
param(
    [string]$Url = 'https://github.com/BtbN/FFmpeg-Builds/releases/download/autobuild-2026-12-07-13-42/ffmpeg-n9.1-12-g79619c55e3-win64-lgpl-shared-9.1.zip',
    [string]$Sha256 = '0a815b30835695c08bdcc280ae288378d636f3d42f1421521ce74df3ce9e0a4c',
    [string]$Destination
)

$ErrorActionPreference = 'Stop'
if (-not $Destination) {
    $scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
    $Destination = Join-Path $scriptDir '..\src\CctvTray.App\Tools\ffmpeg'
}
$ProgressPreference = 'SilentlyContinue'
$Sha256 = $Sha256.ToLowerInvariant()

# Nur diese Dateien braucht die App (ffmpeg.exe des Shared-Builds plus seine DLLs).
$files = @(
    'ffmpeg.exe',
    'avcodec-63.dll', 'avdevice-63.dll', 'avfilter-12.dll', 'avformat-63.dll',
    'avutil-61.dll', 'swresample-7.dll', 'swscale-10.dll'
)

$localAppData = if ($env:LOCALAPPDATA) { $env:LOCALAPPDATA } else { [Environment]::GetFolderPath('LocalApplicationData') }
$cache = Join-Path $localAppData "CCTVTray-dev\ffmpeg\$Sha256"
$zip = Join-Path $cache 'ffmpeg.zip'
$extracted = Join-Path $cache 'bin'
$Destination = [IO.Path]::GetFullPath($Destination)

function Test-UpToDate {
    foreach ($name in $files) {
        $source = Join-Path $extracted $name
        $target = Join-Path $Destination $name
        if (-not (Test-Path $target) -or (Get-Item $source).Length -ne (Get-Item $target).Length) { return $false }
    }
    $marker = Join-Path $Destination '.sha256'
    return (Test-Path $marker) -and ((Get-Content $marker -Raw).Trim() -eq $Sha256)
}

if (-not (Test-Path (Join-Path $extracted 'ffmpeg.exe'))) {
    New-Item -ItemType Directory -Force -Path $cache | Out-Null
    if (-not (Test-Path $zip) -or (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant() -ne $Sha256) {
        Write-Host "Lade $Url"
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri $Url -OutFile $zip -UseBasicParsing
    }

    $actual = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $Sha256) {
        Remove-Item $zip -Force
        throw "SHA-256 stimmt nicht: erwartet $Sha256, erhalten $actual."
    }

    $temp = Join-Path $cache 'unzip'
    if (Test-Path $temp) { Remove-Item $temp -Recurse -Force }
    Expand-Archive -Path $zip -DestinationPath $temp
    $bin = Get-ChildItem $temp -Directory | ForEach-Object { Join-Path $_.FullName 'bin' } | Select-Object -First 1
    $license = Get-ChildItem $temp -Directory | ForEach-Object { Join-Path $_.FullName 'LICENSE.txt' } | Select-Object -First 1
    New-Item -ItemType Directory -Force -Path $extracted | Out-Null
    foreach ($name in $files) {
        $source = Join-Path $bin $name
        if (-not (Test-Path $source)) { throw "Im Archiv fehlt $name." }
        Copy-Item $source $extracted -Force
    }
    if (Test-Path $license) { Copy-Item $license (Join-Path $cache 'LICENSE.txt') -Force }
    Remove-Item $temp -Recurse -Force
}

if (Test-UpToDate) {
    Write-Host "ffmpeg ist aktuell: $Destination"
    return
}

New-Item -ItemType Directory -Force -Path $Destination | Out-Null
foreach ($name in $files) {
    Copy-Item (Join-Path $extracted $name) $Destination -Force
}
Set-Content -Path (Join-Path $Destination '.sha256') -Value $Sha256 -Encoding ascii
Write-Host "ffmpeg liegt in $Destination"
