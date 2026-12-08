# Misst CPU, Arbeitsspeicher und Proxy-Verkehr der App (quickstart.md V3, V20; SC-002, SC-003).
# Voraussetzung: dotnet build CctvTray.slnx -c Debug
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/measure.ps1 [-Streams url1,url2,url3,url4] [-OpenSeconds 300]
# Ablauf: App mit 4 Kameras (2×2-Raster) über --dev-toggle-test starten, Flyout OpenSeconds offen messen,
# Flyout schließen, 70 s warten, dann 60 s geschlossen messen. CPU = Summe CCTVTray + aller msedgewebview2-
# Nachfahren, bezogen auf alle logischen Kerne. Ergebnis: Markdown-Tabelle auf der Konsole und in
# artifacts/measure.md, Exit-Code 0, wenn alle Ziele erreicht sind.
# Stream-Modus (specs/002 SC-103): powershell -ExecutionPolicy Bypass -File tools/measure.ps1 -Stream [-VideoDevice "<name>"]
#   [-Quality 720p] [-StreamSeconds 60]: sendet ohne -VideoDevice die Testquelle, misst nach 10 s Anlauf die CPU des
#   ffmpeg-Kindprozesses (und der App) über StreamSeconds; Ergebnis in artifacts/measure-stream.md, Ziel ffmpeg < 15 %.
param(
    [switch]$Stream,
    [string]$VideoDevice = '',
    [string]$Quality = '720p',
    [int]$StreamSeconds = 60,
    [string[]]$Streams = @(
        'https://test-streams.mux.dev/x36xhzz/x36xhzz.m3u8',
        'https://demo.unified-streaming.com/k8s/features/stable/video/tears-of-steel/tears-of-steel.ism/.m3u8',
        'https://test-streams.mux.dev/x36xhzz/x36xhzz.m3u8',
        'https://demo.unified-streaming.com/k8s/features/stable/video/tears-of-steel/tears-of-steel.ism/.m3u8'),
    [int]$OpenSeconds = 300,
    [int]$ClosedWaitSeconds = 70,
    [int]$ClosedSeconds = 60
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe'
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force $artifacts | Out-Null
$cores = [Environment]::ProcessorCount

$home_ = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-measure-$PID"
Remove-Item -Recurse -Force $home_ -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $home_ | Out-Null

if ($Stream) {
    if (Get-Process CCTVTray -ErrorAction SilentlyContinue) { throw 'Es läuft bereits eine CCTV-Tray-Instanz.' }
    $streamSettings = @{ quality = $Quality; port = 47124 }
    if ($VideoDevice) { $streamSettings.videoDevice = $VideoDevice }
    @{ schemaVersion = 2; cameras = @(); stream = $streamSettings } | ConvertTo-Json -Depth 5 |
        Set-Content -Path (Join-Path $home_ 'settings.json') -Encoding UTF8
    $appArgs = @('--dev-stream-start')
    if (-not $VideoDevice) { $appArgs += '--dev-stream-testsrc' }
    $env:CCTVTRAY_HOME = $home_
    $app = Start-Process -FilePath $exe -ArgumentList $appArgs -PassThru
    $env:CCTVTRAY_HOME = $null
    $logText = { Get-ChildItem (Join-Path $home_ 'logs') -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object {
        $s = [System.IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
        try { (New-Object System.IO.StreamReader($s)).ReadToEnd() } finally { $s.Dispose() } } }
    try {
        $deadline = (Get-Date).AddSeconds(30)
        while (-not ((& $logText) -match 'dev-stream: live=') -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
        $result = [regex]::Match((& $logText), 'dev-stream: live=(\w+)').Groups[1].Value
        if ($result -ne 'true') { throw "Sendung nicht live ($result), siehe $home_\logs" }
        $encoder = [regex]::Match((& $logText), 'Encoder-Wahl: (\S+) \(').Groups[1].Value
        $ffId = [int](Get-CimInstance Win32_Process -Filter "Name = 'ffmpeg.exe' AND ParentProcessId = $($app.Id)").ProcessId
        $ff = Get-Process -Id $ffId
        Write-Host "Live mit $encoder, ffmpeg PID $ffId; 10 s Anlauf, dann $StreamSeconds s Messung …"
        Start-Sleep -Seconds 10
        $samples = @()
        $ff.Refresh(); $app.Refresh()
        $ff0 = $ff.TotalProcessorTime.TotalSeconds; $app0 = $app.TotalProcessorTime.TotalSeconds; $t0 = Get-Date
        $start = $t0; $ffStart = $ff0; $appStart = $app0
        while (((Get-Date) - $start).TotalSeconds -lt $StreamSeconds) {
            Start-Sleep -Seconds 5
            if ($ff.HasExited) { throw "ffmpeg wurde während der Messung beendet, siehe $home_\logs" }
            $ff.Refresh()
            $ff1 = $ff.TotalProcessorTime.TotalSeconds; $t1 = Get-Date
            $samples += [math]::Max(0.0, ($ff1 - $ff0) / ($t1 - $t0).TotalSeconds / $cores * 100)
            $ff0 = $ff1; $t0 = $t1
        }
        $ff.Refresh(); $app.Refresh()
        $elapsed = ((Get-Date) - $start).TotalSeconds
        $ffMean = ($ff.TotalProcessorTime.TotalSeconds - $ffStart) / $elapsed / $cores * 100
        $ffMax = ($samples | Measure-Object -Maximum).Maximum
        $appMean = ($app.TotalProcessorTime.TotalSeconds - $appStart) / $elapsed / $cores * 100
        $ffMem = $ff.PrivateMemorySize64 / 1MB
    }
    finally {
        if (-not $app.HasExited) {
            $env:CCTVTRAY_HOME = $home_
            Start-Process -FilePath $exe -ArgumentList '--dev-exit' -Wait
            $env:CCTVTRAY_HOME = $null
            if (-not $app.WaitForExit(10000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
        }
    }

    $source = if ($VideoDevice) { 'Webcam ' + $VideoDevice } else { 'Testquelle testsrc2' }
    $cpuName = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name.Trim()
    $ok = $ffMean -lt 15
    $md = @(
        "| Messung | Wert | Ziel |",
        "|---|---|---|",
        ("| Quelle / Qualität / Encoder | {0} / {1} / {2} | – |" -f $source, $Quality, $encoder),
        ("| CPU ffmpeg ({0} s, Mittel / Max 5-s-Fenster, {1} logische Kerne, {2}) | {3:F1} % / {4:F1} % | < 15 % |" -f $StreamSeconds, $cores, $cpuName, $ffMean, $ffMax),
        ("| CPU CCTVTray (HTTP-Server, ohne Zuschauer) | {0:F2} % | – |" -f $appMean),
        ("| Privater Speicher ffmpeg | {0:F0} MB | – |" -f $ffMem)
    ) -join "`n"
    Write-Host $md
    Set-Content -Path (Join-Path $artifacts 'measure-stream.md') -Value $md -Encoding UTF8
    Write-Host ($(if ($ok) { 'PASS' } else { 'FAIL' }))
    if ($ok) { Remove-Item -Recurse -Force $home_ -ErrorAction SilentlyContinue } else { Write-Host "Log: $home_\logs" }
    exit ($(if ($ok) { 0 } else { 1 }))
}

$i = 0
# Gleiche Adressen sind in settings.json verboten; Wiederholungen bekommen einen Query-Parameter.
$seen = @{}
$cameras = @($Streams | ForEach-Object {
    $i++
    $url = if ($seen.ContainsKey($_)) { $_ + $(if ($_.Contains('?')) { '&' } else { '?' }) + "cam=$i" } else { $_ }
    $seen[$_] = $true
    @{ id = [guid]::NewGuid().ToString(); name = "CAM $i"; streamUrl = $url; enabled = $true }
})
@{ schemaVersion = 1; cameras = $cameras } | ConvertTo-Json -Depth 5 |
    Set-Content -Path (Join-Path $home_ 'settings.json') -Encoding UTF8

function ReadLog {
    Get-ChildItem (Join-Path $home_ 'logs') -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object {
        $s = [System.IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
        try { (New-Object System.IO.StreamReader($s)).ReadToEnd() } finally { $s.Dispose() }
    }
}

function WaitLog([string]$pattern, [int]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        if ((ReadLog) -match $pattern) { return $true }
        Start-Sleep -Milliseconds 500
    } while ((Get-Date) -lt $deadline)
    throw "Log-Eintrag '$pattern' nicht gefunden"
}

function LogTime([string]$line) {
    [datetime]::ParseExact(($line -split ' ')[0..1] -join ' ', 'yyyy-MM-dd HH:mm:ss.fff', $null)
}

# Log-Zeilen des Stream-Proxys mit Zeitstempel in [from, to).
function ProxyLines([datetime]$from, [datetime]$to) {
    (ReadLog) -split "`n" | Where-Object { $_ -match '^\S+ \S+ \S+ .*Proxy: ' } | Where-Object {
        $t = LogTime $_
        $t -ge $from -and $t -lt $to
    }
}

# Prozessbaum der App: CCTVTray und alle Nachfahren (WebView2-Browser, Renderer, GPU, Utility).
function AppProcesses([int]$rootId) {
    $all = @(Get-CimInstance Win32_Process -Property ProcessId, ParentProcessId)
    $ids = [System.Collections.Generic.HashSet[int]]::new()
    [void]$ids.Add($rootId)
    do {
        $added = $false
        foreach ($p in $all) {
            if ($ids.Contains([int]$p.ParentProcessId) -and $ids.Add([int]$p.ProcessId)) { $added = $true }
        }
    } while ($added)
    @($ids | ForEach-Object { Get-Process -Id $_ -ErrorAction SilentlyContinue })
}

function CpuSeconds($procs) {
    $sum = 0.0
    foreach ($p in $procs) { try { $p.Refresh(); $sum += $p.TotalProcessorTime.TotalSeconds } catch { } }
    $sum
}

# Privater Arbeitssatz wie die Spalte „Arbeitsspeicher“ im Task-Manager (geteilte Seiten zählen nicht mehrfach).
function PrivateWorkingSetMb($procs) {
    $ids = @($procs | ForEach-Object { $_.Id })
    $perf = Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Property IDProcess, WorkingSetPrivate
    $mine = @($perf | Where-Object { $ids -contains [int]$_.IDProcess } | Sort-Object WorkingSetPrivate -Descending)
    $script:lastBreakdown = ($mine | Select-Object -First 3 | ForEach-Object { '{0}: {1:F0} MB' -f $_.Name, ($_.WorkingSetPrivate / 1MB) }) -join ', '
    ($mine | Measure-Object -Property WorkingSetPrivate -Sum).Sum / 1MB
}

function NetBytes { (Get-NetAdapterStatistics | Measure-Object -Property ReceivedBytes -Sum).Sum }

# Misst über $seconds: mittlere/maximale CPU in Prozent aller Kerne, maximalen Arbeitsspeicher in MB, Netz-Bytes.
# Mit -KeepOpen wird ein von außen geschlossenes Flyout (Tray-Klick, Hotkey) per zweiter Instanz mit --show
# wieder geöffnet; die Streams laufen im Nachlauf weiter.
function Measure-Phase([int]$rootId, [int]$seconds, [switch]$KeepOpen) {
    $samples = @(); $memMax = 0.0; $reopened = 0
    $hiddenSeen = @((ReadLog) -split "`n" | Where-Object { $_ -match 'Flyout hidden' }).Count
    $net0 = NetBytes
    $start = Get-Date
    $procs = AppProcesses $rootId
    $cpu0 = CpuSeconds $procs; $t0 = Get-Date
    while (((Get-Date) - $start).TotalSeconds -lt $seconds) {
        Start-Sleep -Seconds 5
        if ($app.HasExited) { throw "App wurde während der Messung beendet (Exit-Code $($app.ExitCode)), siehe $home_\logs" }
        if ($KeepOpen) {
            $hidden = @((ReadLog) -split "`n" | Where-Object { $_ -match 'Flyout hidden' }).Count
            if ($hidden -gt $hiddenSeen) {
                $env:CCTVTRAY_HOME = $home_
                Start-Process -FilePath $exe -ArgumentList '--show' -Wait
                $env:CCTVTRAY_HOME = $null
                $hiddenSeen = $hidden; $reopened++
            }
        }
        $procs = AppProcesses $rootId
        $cpu1 = CpuSeconds $procs; $t1 = Get-Date
        # 0.0 statt 0: sonst wählt PowerShell Max(int, int) und schneidet die Nachkommastellen ab.
        $samples += [math]::Max(0.0, ($cpu1 - $cpu0) / ($t1 - $t0).TotalSeconds / $cores * 100)
        $mem = PrivateWorkingSetMb $procs
        if ($mem -gt $memMax) { $memMax = $mem; $memTop = $script:lastBreakdown }
        $cpu0 = $cpu1; $t0 = $t1
    }
    [pscustomobject]@{
        Start = $start
        End = Get-Date
        CpuMean = ($samples | Measure-Object -Average).Average
        CpuMax = ($samples | Measure-Object -Maximum).Maximum
        MemMaxMb = $memMax
        MemTop = $memTop
        NetMb = ((NetBytes) - $net0) / 1MB
        Processes = $procs.Count
        Reopened = $reopened
    }
}

# Großzügige Reserven, weil jede Stichprobe die Prozessliste abfragt und die Messung dadurch nachläuft.
$hold = $OpenSeconds + 45
$after = $ClosedWaitSeconds + $ClosedSeconds + 60
$env:CCTVTRAY_HOME = $home_
$app = Start-Process -FilePath $exe -ArgumentList @('--dev-toggle-test', '--dev-toggle-pin', "--dev-toggle-hold=$hold", "--dev-toggle-after=$after") -PassThru
$env:CCTVTRAY_HOME = $null
try {
    WaitLog 'toggle-test: Phase 3' 60 | Out-Null
    Write-Host "Flyout offen, 15 s Anlauf …"
    Start-Sleep -Seconds 15
    Write-Host "Messe $OpenSeconds s offen …"
    $open = Measure-Phase $app.Id $OpenSeconds -KeepOpen
    $liveCount = ([regex]::Matches((ReadLog), 'state=live')).Count

    # Ab dem Zeitstempel im Log rechnen, nicht ab dem Erkennen (Abfrage kann nachlaufen).
    WaitLog 'toggle-test: Phase 4' ($hold + 30) | Out-Null
    $line = (ReadLog) -split "`n" | Where-Object { $_ -match 'toggle-test: Phase 4' } | Select-Object -First 1
    $closedAt = LogTime $line
    $quietFrom = $closedAt.AddSeconds($ClosedWaitSeconds)
    Write-Host "Flyout geschlossen um $($closedAt.ToString('HH:mm:ss')), Messung ab $($quietFrom.ToString('HH:mm:ss')) …"
    $wait = ($quietFrom - (Get-Date)).TotalSeconds
    if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]($wait * 1000)) }
    Write-Host "Messe $ClosedSeconds s geschlossen …"
    $closed = Measure-Phase $app.Id $ClosedSeconds

    # Proxy-Antworten = Playlist- und Segment-Abrufe; nach Schließen + Wartezeit dürfen keine mehr kommen.
    $proxyOpen = @(ProxyLines $open.Start $open.End)
    $proxyAfter = @(ProxyLines $quietFrom ([datetime]::MaxValue))
}
finally {
    if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
}

$ok = $open.CpuMean -lt 15 -and $closed.CpuMean -lt 1 -and $proxyOpen.Count -gt 0 -and $proxyAfter.Count -eq 0 -and $open.MemMaxMb -lt 300
$md = @(
    "| Messung | Wert | Ziel |",
    "|---|---|---|",
    ("| CPU offen (2×2, {0} s, Mittel / Max) | {1:F1} % / {2:F1} % | < 15 % |" -f $OpenSeconds, $open.CpuMean, $open.CpuMax),
    ("| Arbeitsspeicher offen (privater Arbeitssatz, max., {0} Prozesse; größte: {2}) | {1:F0} MB | < 300 MB |" -f $open.Processes, $open.MemMaxMb, $open.MemTop),
    ("| Proxy-Antworten offen (200 / gesamt) | {0} / {1} | > 0 |" -f @($proxyOpen | Where-Object { $_ -match 'Proxy: 200 ' }).Count, $proxyOpen.Count),
    ("| Netz empfangen offen (alle Adapter) | {0:F1} MB | – |" -f $open.NetMb),
    ("| CPU geschlossen ({0}–{1} s nach Schließen, Mittel) | {2:F2} % | < 1 % |" -f $ClosedWaitSeconds, ($ClosedWaitSeconds + $ClosedSeconds), $closed.CpuMean),
    ("| Proxy-Antworten geschlossen | {0} | 0 |" -f $proxyAfter.Count),
    ("| Netz empfangen geschlossen (alle Adapter) | {0:F2} MB | – |" -f $closed.NetMb),
    ("| Arbeitsspeicher geschlossen (max., {0} Prozesse) | {1:F0} MB | < 300 MB |" -f $closed.Processes, $closed.MemMaxMb),
    ("| `state=live`-Meldungen | {0} | ≥ 4 |" -f $liveCount),
    ("| Flyout von außen geschlossen und wieder geöffnet | {0} | – |" -f $open.Reopened)
) -join "`n"
Write-Host $md
Set-Content -Path (Join-Path $artifacts 'measure.md') -Value $md -Encoding UTF8
Write-Host ($(if ($ok) { 'PASS' } else { 'FAIL' }))
if ($ok) { Remove-Item -Recurse -Force $home_ -ErrorAction SilentlyContinue } else { Write-Host "Log: $home_\logs" }
exit ($(if ($ok) { 0 } else { 1 }))
