# Ende-zu-Ende-Prüfung des eigenen Streams mit zwei Instanzen (specs/002-eigener-stream/quickstart.md, V21, V23–V25, V27).
# Voraussetzung: powershell -File tools/fetch-ffmpeg.ps1 und dotnet build CctvTray.slnx -c Debug; keine CCTV-Tray-Instanz läuft.
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/verify-stream-e2e.ps1 [-Port 47124] [-Exe <pfad>]
# Ablauf (beide Instanzen mit eigenem CCTVTRAY_HOME, die Einzelinstanz-Sperre gilt je Ordner):
#   1. A startet mit --dev-stream-testsrc --dev-stream-start auf der LAN-Adresse (nicht 127.0.0.1); Zeit bis zum ersten Segment.
#   2. B startet mit --dev-monitor und dem Link von A als einziger Kamera; wartet auf „tile.state CAM 01 live“.
#   3. A meldet im Log „Sendung: 1 Zuschauer“; falscher Token liefert 404.
#   4. A stoppt die Sendung (--dev-stream-stop); B meldet „tile.state CAM 01 nosignal“.
#   5. Beide Instanzen werden beendet, die Testordner gelöscht.
# Ergebnis: PASS/FAIL je Prüfung, Tabelle in artifacts/verify-stream-e2e.md, Exit-Code 0 bei Erfolg.
param(
    [int]$Port = 47124,
    [string]$Exe = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Exe) { $Exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe' }
$ffmpeg = Join-Path (Split-Path -Parent $Exe) 'Tools/ffmpeg/ffmpeg.exe'
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force $artifacts | Out-Null

if (-not (Test-Path $Exe)) { throw "App fehlt: $Exe (zuerst dotnet build)" }
if (-not (Test-Path $ffmpeg)) { throw "ffmpeg fehlt: $ffmpeg (zuerst tools/fetch-ffmpeg.ps1)" }
if (Get-Process CCTVTray -ErrorAction SilentlyContinue) { throw 'Es läuft bereits eine CCTV-Tray-Instanz.' }

# Bevorzugte private IPv4-Adresse (aktiver Adapter mit Gateway), wie LanAddressSelector.
$lan = [System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
    Where-Object { $_.OperationalStatus -eq 'Up' -and $_.NetworkInterfaceType -ne 'Loopback' -and
        @($_.GetIPProperties().GatewayAddresses | Where-Object { $_.Address.AddressFamily -eq 'InterNetwork' }).Count -gt 0 } |
    ForEach-Object { $_.GetIPProperties().UnicastAddresses } |
    Where-Object { $_.Address.AddressFamily -eq 'InterNetwork' -and -not [System.Net.IPAddress]::IsLoopback($_.Address) } |
    ForEach-Object { $_.Address.ToString() } | Select-Object -First 1
if (-not $lan) { throw 'Keine LAN-Adresse gefunden.' }

$bytes = New-Object byte[] 16
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$token = [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
$url = "http://${lan}:$Port/live/$token/index.m3u8"
$loopUrl = "http://127.0.0.1:$Port/live/$token/index.m3u8"

$tmp = [System.IO.Path]::GetTempPath()
$homeA = Join-Path $tmp "cctvtray-e2e-a-$PID"
$homeB = Join-Path $tmp "cctvtray-e2e-b-$PID"
foreach ($h in $homeA, $homeB) {
    Remove-Item -Recurse -Force $h -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $h | Out-Null
}
@{ schemaVersion = 2; cameras = @(); stream = @{ quality = '720p'; port = $Port; token = $token; bindAddress = $lan } } |
    ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $homeA 'settings.json') -Encoding UTF8
@{ schemaVersion = 2; cameras = @(@{ id = [guid]::NewGuid().ToString(); name = 'STREAM A'; streamUrl = $url; enabled = $true }) } |
    ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $homeB 'settings.json') -Encoding UTF8

$script:failed = 0
$rows = New-Object System.Collections.Generic.List[string]
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "PASS  $name $detail" } else { Write-Host "FAIL  $name $detail"; $script:failed++ }
    $rows.Add("| $name | $(if ($ok) { 'PASS' } else { 'FAIL' }) | $detail |")
}

function ReadLog([string]$h) {
    Get-ChildItem (Join-Path $h 'logs') -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object {
        $s = [System.IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
        try { (New-Object System.IO.StreamReader($s)).ReadToEnd() } finally { $s.Dispose() }
    }
}

function LogLine([string]$h, [string]$pattern) {
    (ReadLog $h) -split "`n" | Where-Object { $_ -match $pattern } | Select-Object -First 1
}

function WaitFor([scriptblock]$condition, [double]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 100
    } while ((Get-Date) -lt $deadline)
    return [bool](& $condition)
}

function StartApp([string]$h, [string[]]$arguments) {
    $env:CCTVTRAY_HOME = $h
    try { Start-Process -FilePath $Exe -ArgumentList $arguments -PassThru } finally { $env:CCTVTRAY_HOME = $null }
}

function Playlist([string]$u) {
    try {
        $r = Invoke-WebRequest -Uri $u -UseBasicParsing -TimeoutSec 2
        $text = [System.Text.Encoding]::UTF8.GetString($r.Content)
        if ($r.StatusCode -eq 200 -and $text -match '(?m)^seg_\d{5}\.ts') { return $text }
    } catch { }
    return $null
}

function LogTime([string]$line) {
    [datetime]::ParseExact(($line -split ' ')[0..1] -join ' ', 'yyyy-MM-dd HH:mm:ss.fff', $null)
}

$a = $null
$b = $null
try {
    # 1. A sendet die Testquelle auf der LAN-Adresse.
    $a = StartApp $homeA @('--dev-stream-testsrc', '--dev-stream-start')
    if (-not (WaitFor { LogLine $homeA 'dev-stream: Start angefordert' } 30)) { throw 'A: Start wurde nicht angefordert' }
    $requested = Get-Date
    # Das Skript fragt über 127.0.0.1 ab, damit es als eigener Zuschauer zählt und B (LAN-Adresse) unterscheidbar bleibt.
    $segmentOk = WaitFor { $null -ne (Playlist $loopUrl) } 15
    $toSegment = ((Get-Date) - $requested).TotalSeconds
    Check 'A: erstes Segment binnen 5 s (SC-101)' ($segmentOk -and $toSegment -le 5) ('{0:F2} s ab Start-Anforderung' -f $toSegment)

    # 2. B zeigt den Link von A als Kamera.
    $bStart = Get-Date
    $b = StartApp $homeB @('--dev-monitor')
    $twoRunning = WaitFor { -not $b.HasExited -and -not $a.HasExited } 3
    Check 'Zwei Instanzen mit getrenntem CCTVTRAY_HOME laufen parallel' $twoRunning "A $($a.Id), B $($b.Id)"
    $liveOk = WaitFor { LogLine $homeB 'tile\.state CAM 01 live' } 30
    $liveLine = "$(LogLine $homeB 'tile\.state CAM 01 live')"
    $toPicture = ((Get-Date) - $bStart).TotalSeconds
    Check 'B: Kachel spielt den Stream von A binnen 10 s (SC-102)' ($liveOk -and $toPicture -le 10) ('{0:F2} s ab Start von B; {1}' -f $toPicture, $liveLine.Trim())

    # 3. A zählt B als Zuschauer: 127.0.0.1 (Skript) + LAN-Adresse (B) = 2; nach 15 s ohne Skript-Abruf bleibt 1 (B).
    $viewerOk = WaitFor {
        $lines = @((ReadLog $homeA) -split "`n" | Where-Object { $_ -match 'Sendung: \d+ Zuschauer' })
        $two = [array]::FindIndex([string[]]$lines, [Predicate[string]] { param($l) $l -match 'Sendung: 2 Zuschauer' })
        $two -ge 0 -and @($lines[($two + 1)..($lines.Count)] | Where-Object { $_ -match 'Sendung: 1 Zuschauer' }).Count -gt 0
    } 30
    $viewerLines = ((ReadLog $homeA) -split "`n" | Where-Object { $_ -match 'Sendung: \d+ Zuschauer' } | ForEach-Object { ($_ -split 'Sendung: ')[1].Trim() }) -join ' → '
    Check 'A: Log meldet B als 1 Zuschauer (US2)' $viewerOk $viewerLines
    $wrongUrl = $url -replace [regex]::Escape($token), 'falscherTokenfalscherT'
    $wrong = try { (Invoke-WebRequest -Uri $wrongUrl -UseBasicParsing -TimeoutSec 2).StatusCode } catch { [int]$_.Exception.Response.StatusCode }
    Check 'Falscher Token → 404 (SC-105)' ($wrong -eq 404) "Status $wrong"

    # 4. A stoppt; B zeigt NO SIGNAL.
    $stopAt = Get-Date
    $fwd = StartApp $homeA @('--dev-stream-stop')
    $fwd.WaitForExit(10000) | Out-Null
    $noSignal = WaitFor { LogLine $homeB 'tile\.state CAM 01 nosignal' } 60
    Check 'B: Übergang zu NO SIGNAL nach Stopp von A' $noSignal ('{0:F2} s nach Stopp' -f ((Get-Date) - $stopAt).TotalSeconds)

    $tokenInLog = ((ReadLog $homeA) -match [regex]::Escape($token))
    Check 'Token steht nicht im Log von A' (-not $tokenInLog)
}
finally {
    foreach ($h in $homeA) {
        if ($a -and -not $a.HasExited) {
            $fwd = StartApp $h @('--dev-exit')
            $fwd.WaitForExit(10000) | Out-Null
            $a.WaitForExit(5000) | Out-Null
        }
    }
    foreach ($p in $a, $b) {
        if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue; $p.WaitForExit(5000) | Out-Null }
    }
}

$md = (@('| Prüfung | Ergebnis | Detail |', '|---|---|---|') + $rows) -join "`n"
Set-Content -Path (Join-Path $artifacts 'verify-stream-e2e.md') -Value $md -Encoding UTF8
if ($script:failed -eq 0) {
    Write-Host 'PASS'
    Start-Sleep -Seconds 1
    Remove-Item -Recurse -Force $homeA, $homeB -ErrorAction SilentlyContinue
    exit 0
}
Write-Host "FAIL ($script:failed) – Logs: $homeA\logs, $homeB\logs"
exit 1
