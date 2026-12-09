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
# Bewegungs-Modus (specs/003 SC-203): powershell -ExecutionPolicy Bypass -File tools/measure.ps1 -Motion
#   [-MotionStreams url1,url2] [-MotionSeconds 60]: startet die App mit geschlossenem Flyout, misst 20 s ohne Erkennung
#   (Grundlinie), schaltet sie per „Konfiguration neu laden“ für alle Kameras ein und misst nach 15 s Anlauf über
#   MotionSeconds CPU (ffmpeg-Dekoder + Mehrverbrauch CCTVTray) und zusätzlichen privaten Arbeitsspeicher je Kamera.
#   Ergebnis in artifacts/measure-motion.md, Ziele ≤ 5 % CPU und ≤ 80 MB je Kamera. -MotionSensitivity 1–10 (Standard 5)
#   setzt die Empfindlichkeit; -KeepHome behält den Testordner mit Ereignissen und Bildern zum Ansehen.
# Dauertest (specs/003 V40): powershell -ExecutionPolicy Bypass -File tools/measure.ps1 -Soak [-SoakMinutes 30]
#   startet die App mit geschlossenem Flyout und 3 überwachten Prüfclip-Kameras (moving-box, two-phases, fmp4-box als
#   endlose Schleife über --dev-serve-folder, <clip>/loop.m3u8), nimmt alle 15 s den privaten Arbeitssatz von App und
#   Dekodern auf und vergleicht jede Minute ab Minute 6 mit Minute 5 (Fehler bei > 20 % Zuwachs). Nach dem Beenden
#   darf kein ffmpeg aus dem Programmordner übrig sein. Ergebnis in artifacts/measure-soak.md.
param(
    [switch]$Stream,
    [switch]$Motion,
    [switch]$Soak,
    [int]$SoakMinutes = 30,
    [string[]]$MotionStreams = @(
        'https://hofkamera.weidezaun.net/hls/cam1/index.m3u8',
        'https://hofkamera.weidezaun.net/hls/cam2/index.m3u8'),
    [int]$MotionSeconds = 60,
    [int]$MotionSensitivity = 5,
    [switch]$KeepHome,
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

if ($Soak) {
    $exePath = (Resolve-Path $exe).Path
    if (Get-Process CCTVTray -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exePath }) { throw 'Es läuft bereits eine Instanz dieses Builds.' }
    $clips = Join-Path $root 'artifacts/motion-clips'
    if (-not (Test-Path (Join-Path $clips 'fmp4-box/index.m3u8'))) {
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'make-motion-clips.ps1')
        if ($LASTEXITCODE -ne 0) { throw 'make-motion-clips.ps1 fehlgeschlagen' }
    }
    $ffmpegDir = (Resolve-Path (Join-Path (Split-Path -Parent $exePath) 'Tools/ffmpeg')).Path
    $soakPort = 47133
    $soakClips = 'moving-box', 'two-phases', 'fmp4-box'
    $soakCameras = @($soakClips | ForEach-Object {
        [ordered]@{ id = [guid]::NewGuid().ToString(); name = $_.ToUpperInvariant(); streamUrl = "http://127.0.0.1:$soakPort/$_/loop.m3u8"
            enabled = $true; motion = [ordered]@{ enabled = $true; sensitivity = 5 } }
    })
    # Flyout bleibt zu: Erkennung läuft nur im Hintergrund.
    [ordered]@{ schemaVersion = 2; cameras = $soakCameras; motion = [ordered]@{ enabled = $true; autoOpen = $false; autoSwitch = $false } } |
        ConvertTo-Json -Depth 6 | Set-Content -Path (Join-Path $home_ 'settings.json') -Encoding UTF8
    function SoakLog { Get-ChildItem (Join-Path $home_ 'logs') -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object {
        $s = [System.IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
        try { (New-Object System.IO.StreamReader($s)).ReadToEnd() } finally { $s.Dispose() } } }
    function OwnFfmpeg { @(Get-Process ffmpeg -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($ffmpegDir, 'OrdinalIgnoreCase') }) }
    if ((OwnFfmpeg).Count -gt 0) { throw 'Vor dem Start laufen schon ffmpeg-Prozesse aus diesem Build.' }

    $env:CCTVTRAY_HOME = $home_
    $app = Start-Process -FilePath $exe -ArgumentList @('--dev-serve-folder', $clips, '--dev-serve-port', $soakPort) -PassThru
    $env:CCTVTRAY_HOME = $null
    $samples = New-Object System.Collections.Generic.List[object]
    $maxDecoders = 0; $minDecoders = [int]::MaxValue
    try {
        $start = Get-Date
        Write-Host "Dauertest $SoakMinutes min mit $($soakCameras.Count) Kameras …"
        while (((Get-Date) - $start).TotalMinutes -lt $SoakMinutes) {
            Start-Sleep -Seconds 15
            if ($app.HasExited) { throw "App wurde während des Dauertests beendet, siehe $home_\logs" }
            $decIds = @(Get-CimInstance Win32_Process -Filter "Name = 'ffmpeg.exe' AND ParentProcessId = $($app.Id)" | ForEach-Object { [int]$_.ProcessId })
            $perf = Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Property IDProcess, WorkingSetPrivate
            $appMb = (@($perf | Where-Object { [int]$_.IDProcess -eq $app.Id }) | Measure-Object -Property WorkingSetPrivate -Sum).Sum / 1MB
            $decMb = (@($perf | Where-Object { $decIds -contains [int]$_.IDProcess }) | Measure-Object -Property WorkingSetPrivate -Sum).Sum / 1MB
            $minute = [int][math]::Floor(((Get-Date) - $start).TotalMinutes)
            $samples.Add([pscustomobject]@{ Minute = $minute; App = $appMb; Dec = $decMb; Decoders = $decIds.Count })
            if ($minute -ge 1) { $maxDecoders = [math]::Max($maxDecoders, $decIds.Count); $minDecoders = [math]::Min($minDecoders, $decIds.Count) }
        }
        $log = SoakLog
        $restarts = ([regex]::Matches($log, 'Pipeline unterbrochen')).Count
        $events = ([regex]::Matches($log, ': Beginn [0-9a-f-]{36} ')).Count
    }
    finally {
        if (-not $app.HasExited) {
            $env:CCTVTRAY_HOME = $home_
            Start-Process -FilePath $exe -ArgumentList '--dev-exit' -Wait
            $env:CCTVTRAY_HOME = $null
            if (-not $app.WaitForExit(15000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
        }
    }
    Start-Sleep -Seconds 3
    $orphans = (OwnFfmpeg).Count

    $perMinute = @($samples | Group-Object Minute | ForEach-Object {
        [pscustomobject]@{ Minute = [int]$_.Name
            App = ($_.Group | Measure-Object App -Average).Average
            Total = ($_.Group | ForEach-Object { $_.App + $_.Dec } | Measure-Object -Average).Average } } | Sort-Object Minute)
    $base = $perMinute | Where-Object Minute -eq 5
    $later = @($perMinute | Where-Object Minute -gt 5)
    $worst = $later | Sort-Object Total -Descending | Select-Object -First 1
    $growth = if ($base -and $worst) { ($worst.Total - $base.Total) / $base.Total * 100 } else { [double]::NaN }
    $last = $perMinute[-1]
    $ok = $base -and $later.Count -gt 0 -and $growth -le 20 -and $orphans -eq 0 -and $minDecoders -ge $soakCameras.Count -and $events -gt 0
    $rows = $perMinute | ForEach-Object { "| {0} | {1:F0} | {2:F0} |" -f $_.Minute, $_.App, $_.Total }
    $md = @(
        "| Messung | Wert | Ziel |",
        "|---|---|---|",
        ("| Kameras / Dauer | {0} ({1}) / {2} min | 3 / 30 min |" -f $soakCameras.Count, ($soakClips -join ', '), $SoakMinutes),
        ("| Privater Arbeitssatz App + Dekoder Minute 5 / letzte Minute | {0:F0} MB / {1:F0} MB | – |" -f $base.Total, $last.Total),
        ("| **Größter Zuwachs ab Minute 5** (Minute {0}) | **{1:F1} %** | ≤ 20 % |" -f $worst.Minute, $growth),
        ("| Dekoder ab Minute 1 (min / max) | {0} / {1} | {2} |" -f $minDecoders, $maxDecoders, $soakCameras.Count),
        ("| Ereignisse / Pipeline-Unterbrechungen | {0} / {1} | > 0 / – |" -f $events, $restarts),
        ("| **Verwaiste ffmpeg nach dem Beenden** | **{0}** | 0 |" -f $orphans),
        "",
        "| Minute | App (MB) | App + Dekoder (MB) |",
        "|---|---|---|"
    ) + $rows -join "`n"
    Write-Host $md
    Set-Content -Path (Join-Path $artifacts 'measure-soak.md') -Value $md -Encoding UTF8
    Write-Host ($(if ($ok) { 'PASS' } else { 'FAIL' }))
    if ($ok) { Remove-Item -Recurse -Force $home_ -ErrorAction SilentlyContinue } else { Write-Host "Log: $home_\logs" }
    exit ($(if ($ok) { 0 } else { 1 }))
}

if ($Motion) {
    $exePath = (Resolve-Path $exe).Path
    if (Get-Process CCTVTray -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exePath }) { throw 'Es läuft bereits eine Instanz dieses Builds.' }
    $n = 0
    $motionCameras = @($MotionStreams | ForEach-Object {
        $n++
        [ordered]@{ id = [guid]::NewGuid().ToString(); name = "CAM $n"; streamUrl = $_; enabled = $true
            motion = [ordered]@{ enabled = $true; sensitivity = $MotionSensitivity } }
    })
    function WriteMotionSettings([bool]$on) {
        [ordered]@{ schemaVersion = 2; cameras = $motionCameras; motion = [ordered]@{ enabled = $on; autoOpen = $false; autoSwitch = $false } } | ConvertTo-Json -Depth 6 |
            Set-Content -Path (Join-Path $home_ 'settings.json') -Encoding UTF8
    }
    function MotionLog { Get-ChildItem (Join-Path $home_ 'logs') -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object {
        $s = [System.IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
        try { (New-Object System.IO.StreamReader($s)).ReadToEnd() } finally { $s.Dispose() } } }
    function Decoders([int]$appId) { @(Get-CimInstance Win32_Process -Filter "Name = 'ffmpeg.exe' AND ParentProcessId = $appId" |
        ForEach-Object { Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue }) }
    function PrivateMb([int[]]$ids) {
        $perf = Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Property IDProcess, WorkingSetPrivate
        (@($perf | Where-Object { $ids -contains [int]$_.IDProcess }) | Measure-Object -Property WorkingSetPrivate -Sum).Sum / 1MB
    }
    # Mittlere CPU (Prozent aller Kerne) und maximaler privater Arbeitssatz über $seconds; Prozesse je Stichprobe neu.
    function MeasureMotion([int]$seconds, [switch]$WithDecoders) {
        $appCpu0 = $app.TotalProcessorTime.TotalSeconds; $t0 = Get-Date
        $decCpu = @{}; $appMem = 0.0; $decMem = 0.0
        while (((Get-Date) - $t0).TotalSeconds -lt $seconds) {
            Start-Sleep -Seconds 5
            if ($app.HasExited) { throw "App wurde während der Messung beendet, siehe $home_\logs" }
            $app.Refresh()
            $decs = if ($WithDecoders) { Decoders $app.Id } else { @() }
            foreach ($d in $decs) { $d.Refresh(); $decCpu[$d.Id] = $d.TotalProcessorTime.TotalSeconds - $(if ($decStart.ContainsKey($d.Id)) { $decStart[$d.Id] } else { 0 }) }
            $appMem = [math]::Max($appMem, (PrivateMb @($app.Id)))
            if ($decs.Count -gt 0) { $decMem = [math]::Max($decMem, (PrivateMb @($decs | ForEach-Object { $_.Id }))) }
        }
        $elapsed = ((Get-Date) - $t0).TotalSeconds
        [pscustomobject]@{
            AppCpu = ($app.TotalProcessorTime.TotalSeconds - $appCpu0) / $elapsed / $cores * 100
            DecCpu = (($decCpu.Values | Measure-Object -Sum).Sum) / $elapsed / $cores * 100
            AppMem = $appMem; DecMem = $decMem; Decoders = $decCpu.Count
        }
    }

    WriteMotionSettings $false
    $env:CCTVTRAY_HOME = $home_
    $app = Start-Process -FilePath $exe -PassThru
    $env:CCTVTRAY_HOME = $null
    try {
        Start-Sleep -Seconds 10
        Write-Host 'Grundlinie ohne Erkennung (20 s) …'
        $decStart = @{}
        $base = MeasureMotion 20
        WriteMotionSettings $true
        $env:CCTVTRAY_HOME = $home_
        Start-Process -FilePath $exe -ArgumentList '--dev-reload-config' -Wait
        $env:CCTVTRAY_HOME = $null
        $deadline = (Get-Date).AddSeconds(60)
        while ((Decoders $app.Id).Count -lt $motionCameras.Count -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }
        if ((Decoders $app.Id).Count -lt $motionCameras.Count) { throw "Nicht alle Dekoder gestartet, siehe $home_\logs" }
        Write-Host "$($motionCameras.Count) Dekoder laufen; 15 s Anlauf, dann $MotionSeconds s Messung …"
        Start-Sleep -Seconds 15
        $decStart = @{}
        foreach ($d in Decoders $app.Id) { $d.Refresh(); $decStart[$d.Id] = $d.TotalProcessorTime.TotalSeconds }
        $on = MeasureMotion $MotionSeconds -WithDecoders
        $log = MotionLog
        $restarts = ([regex]::Matches($log, 'Pipeline unterbrochen')).Count
        $events = ([regex]::Matches($log, ': Beginn [0-9a-f-]{36} ')).Count
    }
    finally {
        if (-not $app.HasExited) {
            $env:CCTVTRAY_HOME = $home_
            Start-Process -FilePath $exe -ArgumentList '--dev-exit' -Wait
            $env:CCTVTRAY_HOME = $null
            if (-not $app.WaitForExit(10000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
        }
    }

    # Die Zahl analysierter Frames steht erst nach dem Beenden im Log; ohne sie wäre eine Messung ohne Dekodierung
    # (z. B. falsches Containerformat) nicht von einer sparsamen zu unterscheiden.
    $frames = ([regex]::Matches((MotionLog), '(\d+) Frames analysiert') | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Sum).Sum
    $minFrames = [int]($motionCameras.Count * 2 * $MotionSeconds * 0.8)
    $count = $motionCameras.Count
    $cpuPer =($on.DecCpu + [math]::Max(0.0, $on.AppCpu - $base.AppCpu)) / $count
    $memPer = ($on.DecMem + [math]::Max(0.0, $on.AppMem - $base.AppMem)) / $count
    $cpuName = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name.Trim()
    $ok = $cpuPer -le 5 -and $memPer -le 80 -and $restarts -eq 0 -and $frames -ge $minFrames
    $md = @(
        "| Messung | Wert | Ziel |",
        "|---|---|---|",
        ("| Kameras / Dauer / Rechner | {0} / {1} s / {2}, {3} logische Kerne | – |" -f $count, $MotionSeconds, $cpuName, $cores),
        ("| CPU ffmpeg-Dekoder gesamt (Mittel) | {0:F2} % | – |" -f $on.DecCpu),
        ("| CPU CCTVTray ohne / mit Erkennung | {0:F2} % / {1:F2} % | – |" -f $base.AppCpu, $on.AppCpu),
        ("| **CPU je Kamera** (Dekoder + Mehrverbrauch App) | **{0:F2} %** | ≤ 5 % |" -f $cpuPer),
        ("| Privater Arbeitsspeicher Dekoder gesamt (max.) | {0:F0} MB | – |" -f $on.DecMem),
        ("| Privater Arbeitsspeicher CCTVTray ohne / mit Erkennung | {0:F0} MB / {1:F0} MB | – |" -f $base.AppMem, $on.AppMem),
        ("| **Zusätzlicher Arbeitsspeicher je Kamera** | **{0:F0} MB** | ≤ 80 MB |" -f $memPer),
        ("| Analysierte Frames (alle Kameras, bis App-Ende) | {0} | ≥ {1} |" -f $frames, $minFrames),
        ("| Pipeline-Unterbrechungen / Ereignisse in der Messung | {0} / {1} | 0 / – |" -f $restarts, $events)
    ) -join "`n"
    Write-Host $md
    Set-Content -Path (Join-Path $artifacts 'measure-motion.md') -Value $md -Encoding UTF8
    Write-Host ($(if ($ok) { 'PASS' } else { 'FAIL' }))
    if ($ok -and -not $KeepHome) { Remove-Item -Recurse -Force $home_ -ErrorAction SilentlyContinue } else { Write-Host "Testordner: $home_" }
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
