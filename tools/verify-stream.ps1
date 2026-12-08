# Prüft die Sendesitzung mit Testquelle (specs/002-eigener-stream: FR-103, FR-109, FR-110, SC-101, SC-104).
# Voraussetzung: powershell -File tools/fetch-ffmpeg.ps1 und dotnet build CctvTray.slnx -c Debug; keine CCTV-Tray-Instanz läuft.
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/verify-stream.ps1 [-Port 47123] [-Exe <pfad>]
# Ablauf mit eigenem CCTVTRAY_HOME (Token und Port fest in settings.json):
#   1. App mit --dev-stream-testsrc --dev-stream-start: Playlist mit Segment binnen 5 s, Segment abrufbar, Dekodierprobe 3 s.
#   2. --dev-stream-stop (über die Einzelinstanz): binnen 3 s kein ffmpeg, Port frei, Arbeitsordner gelöscht.
#   3. Neustart, ffmpeg von außen beenden: Failed mit Log-Eintrag, Port frei, Ordner gelöscht.
#   4. Neustart, --dev-stream-suspend: Stopp mit Grund „Standby“ im Log.
#   5. Neustart, --dev-exit: App endet, Stopp mit Grund „App-Ende“ im Log, kein ffmpeg.
#   6. App neu mit Sendung, Stop-Process -Force auf die App: ffmpeg endet über das Job-Objekt.
# Ergebnis: PASS/FAIL je Prüfung, Tabelle in artifacts/verify-stream.md, Exit-Code 0 bei Erfolg.
param(
    [int]$Port = 47123,
    [string]$Exe = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Exe) { $Exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe' }
$ffmpeg = Join-Path (Split-Path -Parent $Exe) 'Tools/ffmpeg/ffmpeg.exe'
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force $artifacts | Out-Null
$workRoot = Join-Path ([System.IO.Path]::GetTempPath()) 'CCTVTray-stream'

if (-not (Test-Path $Exe)) { throw "App fehlt: $Exe (zuerst dotnet build)" }
if (-not (Test-Path $ffmpeg)) { throw "ffmpeg fehlt: $ffmpeg (zuerst tools/fetch-ffmpeg.ps1)" }
if (Get-Process CCTVTray -ErrorAction SilentlyContinue) { throw 'Es läuft bereits eine CCTV-Tray-Instanz; sie würde die Prüf-Argumente empfangen.' }

$home_ = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-verify-stream-$PID"
Remove-Item -Recurse -Force $home_ -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $home_ | Out-Null
$bytes = New-Object byte[] 16
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$token = [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
@{ schemaVersion = 2; cameras = @(); stream = @{ quality = '720p'; port = $Port; token = $token } } |
    ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $home_ 'settings.json') -Encoding UTF8
$url = "http://127.0.0.1:$Port/live/$token/index.m3u8"

$script:failed = 0
$rows = New-Object System.Collections.Generic.List[string]
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "PASS  $name $detail" } else { Write-Host "FAIL  $name $detail"; $script:failed++ }
    $rows.Add("| $name | $(if ($ok) { 'PASS' } else { 'FAIL' }) | $detail |")
}

function ReadLog {
    Get-ChildItem (Join-Path $home_ 'logs') -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object {
        $s = [System.IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
        try { (New-Object System.IO.StreamReader($s)).ReadToEnd() } finally { $s.Dispose() }
    }
}

function LogCount([string]$pattern) { @((ReadLog) -split "`n" | Where-Object { $_ -match $pattern }).Count }

function WaitFor([scriptblock]$condition, [double]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 50
    } while ((Get-Date) -lt $deadline)
    return [bool](& $condition)
}

function PortOpen {
    $client = New-Object System.Net.Sockets.TcpClient
    try { $client.Connect('127.0.0.1', $Port); $true } catch { $false } finally { $client.Dispose() }
}

function FfmpegChildren([int]$parentId) {
    @(Get-CimInstance Win32_Process -Filter "Name = 'ffmpeg.exe' AND ParentProcessId = $parentId" -Property ProcessId |
        ForEach-Object { [int]$_.ProcessId })
}

function ProcessAlive([int]$id) { [bool](Get-Process -Id $id -ErrorAction SilentlyContinue) }

function WorkDirs { @(Get-ChildItem $workRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName }) }

# Playlist mit mindestens einem Segment; liefert den Inhalt oder $null.
function Playlist {
    try {
        $r = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 2
        $text = [System.Text.Encoding]::UTF8.GetString($r.Content)
        if ($r.StatusCode -eq 200 -and $text -match '(?m)^seg_\d{5}\.ts') { return $text }
    } catch { }
    return $null
}

function StartApp([string[]]$arguments) {
    $env:CCTVTRAY_HOME = $home_
    try { Start-Process -FilePath $Exe -ArgumentList $arguments -PassThru } finally { $env:CCTVTRAY_HOME = $null }
}

function Forward([string]$argument) {
    $p = StartApp @($argument)
    $p.WaitForExit(10000) | Out-Null
}

function LogTime([string]$line) {
    [datetime]::ParseExact(($line -split ' ')[0..1] -join ' ', 'yyyy-MM-dd HH:mm:ss.fff', $null)
}

# Leitet ein Argument weiter und misst im App-Log die Zeit vom Empfang bis „Stopping → Stopped (<Grund>)“; die App
# schreibt diese Zeile erst, wenn ffmpeg beendet, der Port geschlossen und der Arbeitsordner gelöscht ist.
# Zusätzlich muss $condition (Prüfung von außen) erfüllt sein. Der Start der zweiten Instanz zählt nicht mit.
function ForwardAndMeasure([string]$argument, [string]$reasonPattern, [scriptblock]$condition) {
    $received = "Einzelinstanz: $argument received"
    $stopped = "Stopping . Stopped \($reasonPattern\)"
    $before = LogCount $stopped
    $forwarder = StartApp @($argument)
    $ok = WaitFor { (LogCount $stopped) -gt $before } 10
    $ok = $ok -and (WaitFor $condition 5)
    $forwarder.WaitForExit(10000) | Out-Null
    $lines = (ReadLog) -split "`n"
    $from = $lines | Where-Object { $_ -match $received } | Select-Object -Last 1
    $to = $lines | Where-Object { $_ -match $stopped } | Select-Object -Last 1
    $seconds = if ($from -and $to) { ((LogTime $to) - (LogTime $from)).TotalSeconds } else { [double]::NaN }
    [pscustomobject]@{ Ok = $ok; Seconds = $seconds }
}

# Startet eine Sendung (neu oder per Weiterleitung) und wartet auf live; liefert Sekunden bis zur Playlist mit Segment.
function WaitLive([int]$requestsBefore) {
    if (-not (WaitFor { (LogCount 'dev-stream: Start angefordert') -gt $requestsBefore } 30)) { throw 'Start wurde nicht angefordert' }
    $requested = Get-Date
    $ok = WaitFor { $null -ne (Playlist) } 15
    [pscustomobject]@{ Ok = $ok; Seconds = ((Get-Date) - $requested).TotalSeconds }
}

function Released([int]$ffmpegId) {
    -not (ProcessAlive $ffmpegId) -and -not (PortOpen) -and (WorkDirs).Count -eq 0
}

$app = $null
try {
    # 1. Start mit Testquelle
    $app = StartApp @('--dev-stream-testsrc', '--dev-stream-start')
    $live = WaitLive 0
    Check 'Playlist mit Segment binnen 5 s (SC-101)' ($live.Ok -and $live.Seconds -le 5) ('{0:F2} s ab Start-Anforderung' -f $live.Seconds)
    $playlist = Playlist
    $segment = ([regex]::Match([string]$playlist, '(?m)^seg_\d{5}\.ts')).Value
    $segOk = $false
    if ($segment) {
        $r = Invoke-WebRequest -Uri ($url -replace 'index\.m3u8$', $segment) -UseBasicParsing -TimeoutSec 5
        $segOk = $r.StatusCode -eq 200 -and $r.Headers['Content-Type'] -eq 'video/mp2t' -and $r.Content.Length -gt 0
    }
    Check 'Segment abrufbar' $segOk $segment
    $wrong = try { (Invoke-WebRequest -Uri ($url -replace $token, 'falscherTokenfalscherT') -UseBasicParsing -TimeoutSec 2).StatusCode } catch { [int]$_.Exception.Response.StatusCode }
    Check 'Falscher Token → 404' ($wrong -eq 404) "Status $wrong"
    $hlsOk = $playlist -match '#EXT-X-TARGETDURATION:2' -and -not ($playlist -match '#EXT-X-ENDLIST')
    Check 'Playlist: Segmente 2 s, live (ohne ENDLIST)' $hlsOk

    $decodeErr = Join-Path $home_ 'decode.txt'
    $decode = Start-Process -FilePath $ffmpeg -ArgumentList @('-hide_banner', '-v', 'error', '-i', $url, '-t', '3', '-f', 'null', '-') -NoNewWindow -Wait -PassThru -RedirectStandardError $decodeErr
    $decodeText = (Get-Content $decodeErr -Raw -ErrorAction SilentlyContinue)
    Check 'Dekodierprobe ffmpeg -i <url> -t 3 -f null -' ($decode.ExitCode -eq 0 -and [string]::IsNullOrWhiteSpace($decodeText)) "Exit $($decode.ExitCode) $decodeText"

    $children = FfmpegChildren $app.Id
    Check 'Genau ein ffmpeg-Kindprozess' ($children.Count -eq 1) "PIDs $($children -join ',')"
    $dirs = WorkDirs
    Check 'Arbeitsordner unter %TEMP%\CCTVTray-stream' ($dirs.Count -eq 1) ($dirs -join ',')

    # 2. Stopp über die Einzelinstanz
    $ff = $children[0]
    $stop = ForwardAndMeasure '--dev-stream-stop' 'Senden stoppen' { Released $ff }
    Check 'Stopp: ffmpeg weg, Port frei, Ordner gelöscht binnen 3 s (FR-110, SC-104)' ($stop.Ok -and $stop.Seconds -le 3) ('{0:F2} s vom Empfang bis Stopped (Log)' -f $stop.Seconds)

    # 3. ffmpeg von außen beenden
    $requests = LogCount 'dev-stream: Start angefordert'
    Forward '--dev-stream-start'
    $live = WaitLive $requests
    $ff = (FfmpegChildren $app.Id)[0]
    Stop-Process -Id $ff -Force
    $failedOk = WaitFor { (LogCount 'Live . Failed') -ge 1 -and (Released $ff) } 5
    $failLine = ((ReadLog) -split "`n" | Where-Object { $_ -match 'Sendung fehlgeschlagen' } | Select-Object -First 1)
    Check 'ffmpeg extern beendet → Failed, Log, Port frei, Ordner gelöscht (FR-109)' ($live.Ok -and $failedOk -and $failLine) ([string]$failLine).Trim()
    Check 'Nach Fehler: Failed → Stopped' ((LogCount 'Failed . Stopped') -ge 1)

    # 4. Standby
    $requests = LogCount 'dev-stream: Start angefordert'
    Forward '--dev-stream-start'
    $live = WaitLive $requests
    $ff = (FfmpegChildren $app.Id)[0]
    $suspend = ForwardAndMeasure '--dev-stream-suspend' 'Standby \(simuliert\)' { Released $ff }
    Check 'Standby stoppt die Sendung binnen 3 s (FR-110)' ($live.Ok -and $suspend.Ok -and $suspend.Seconds -le 3) ('{0:F2} s vom Empfang bis Stopped (Log)' -f $suspend.Seconds)

    # 5. App-Ende
    $requests = LogCount 'dev-stream: Start angefordert'
    Forward '--dev-stream-start'
    $live = WaitLive $requests
    $ff = (FfmpegChildren $app.Id)[0]
    $exit = ForwardAndMeasure '--dev-exit' 'App-Ende' { (Released $ff) -and $app.HasExited }
    Check 'App-Ende stoppt die Sendung binnen 3 s (FR-110)' ($live.Ok -and $exit.Ok -and $exit.Seconds -le 3) ('{0:F2} s vom Empfang bis Stopped (Log), App beendet' -f $exit.Seconds)

    # 6. Harter Abbruch der App
    $requests = LogCount 'dev-stream: Start angefordert'
    $app = StartApp @('--dev-stream-testsrc', '--dev-stream-start')
    $live = WaitLive $requests
    $ff = (FfmpegChildren $app.Id)[0]
    $t0 = Get-Date
    Stop-Process -Id $app.Id -Force
    $gone = WaitFor { -not (ProcessAlive $ff) -and -not (PortOpen) } 3
    Check 'Stop-Process -Force auf die App beendet ffmpeg (Job-Objekt)' ($live.Ok -and $gone) ('{0:F2} s' -f ((Get-Date) - $t0).TotalSeconds)
    # Der verwaiste Arbeitsordner wird beim nächsten App-Start gelöscht.
    $leftover = (WorkDirs).Count
    $app = StartApp @('--dev-stream-testsrc')
    $cleaned = WaitFor { (WorkDirs).Count -eq 0 } 10
    Check 'Verwaister Arbeitsordner beim nächsten Start gelöscht' $cleaned "vorher $leftover"
    Forward '--dev-exit'
    $app.WaitForExit(10000) | Out-Null

    $tokenInLog = (ReadLog) -match [regex]::Escape($token)
    Check 'Token steht nicht im Log' (-not $tokenInLog)
}
finally {
    if ($app -and -not $app.HasExited) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
}

$md = (@('| Prüfung | Ergebnis | Detail |', '|---|---|---|') + $rows) -join "`n"
Set-Content -Path (Join-Path $artifacts 'verify-stream.md') -Value $md -Encoding UTF8
if ($script:failed -eq 0) {
    Write-Host 'PASS'
    Remove-Item -Recurse -Force $home_ -ErrorAction SilentlyContinue
    exit 0
}
Write-Host "FAIL ($script:failed) – Log: $home_\logs"
exit 1
