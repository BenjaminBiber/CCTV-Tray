<#
.SYNOPSIS
    Prüft die Bewegungserkennung Ende-zu-Ende mit den Prüfclips (specs/003 SC-201, FR-202, FR-208, FR-210, FR-211).

.DESCRIPTION
    Voraussetzung: dotnet build CctvTray.slnx -c Debug, tools/fetch-ffmpeg.ps1. Fehlen die Clips, ruft das Skript
    tools/make-motion-clips.ps1 auf. Ablauf mit eigenem CCTVTRAY_HOME und geschlossenem Flyout:

      A  Alle Clips als Kameras mit Erkennung an (zone-only mit Zone oben links, fmp4-box als fragmentiertes MP4,
         tiny-box, snow, snow-night und snow-goat mit Empfindlichkeit 10, sonst 5)
         plus eine Offline-Kamera; die App
         liefert die Clips selbst aus (--dev-serve-folder). 20 s nach Clipstart wird der Dekoder von still-noise
         abgeschossen. Danach: Ereignisse je Clip, two-phases genau eins mit Beginn 10 ± 3 s nach Clipstart, Bilder
         (volle Auflösung und 320 px), Verzögerung Segment-Eintreffen → Ereignis ≤ 3 s, ffmpeg im Job-Objekt,
         Absturz und Offline-Kamera ohne Ereignis und ohne Wirkung auf andere Kameras. Clips: two-phases 13–20 s,
         fehlerfrei dekodierbar, H.264 mit moov vor mdat (faststart), Spur ab 5 ± 1 s Clipzeit und höchstens 0,5 s neben
         der Bewegung im Clip (Bildwechsel per ffmpeg-Szenenerkennung); moving-box und fmp4-box mit Clip.
         Die ffmpeg -i-Ausgabe des two-phases-Clips steht in artifacts/verify-motion-clip.txt.
      B  Erkennung einer Kamera aus (Konfiguration neu laden): Pipeline und ffmpeg binnen 3 s beendet.
      C  Globaler Schalter aus: alle Pipelines binnen 3 s beendet, kein ffmpeg mehr.
      D  Globaler Schalter an, Standby (simuliert) stoppt alle Pipelines, Resume startet sie neu.
      E  App hart beenden: das Job-Objekt beendet alle ffmpeg-Prozesse.
      F  Ohne ffmpeg (--dev-motion-no-ffmpeg): Erkennung bleibt aus, Log-Hinweis.
      G  Nur two-phases, Monitor zu, autoOpen an: öffnet ohne Fokuswechsel (GetForegroundWindow vorher = nachher) in
         der Einzelansicht, Kachel markiert ≤ 3 s nach dem Ereignis (Screenshot artifacts/motion-marked.png), schließt
         30 s nach Ende der Markierung wieder.
      H  still-noise + moving-box, Raster offen und angeheftet (--dev-motion-pin), Bedienung per --dev-motion-interact:
         nur markiert, kein Umschalten.

    Ergebnis: Tabelle auf der Konsole und in artifacts/verify-motion.md; Exit-Code 0, wenn alles erfüllt ist.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/verify-motion.ps1
#>
[CmdletBinding()]
param(
    [int]$Port = 47131
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe'
$clips = Join-Path $root 'artifacts/motion-clips'
$ffmpeg = Join-Path $root 'src/CctvTray.App/Tools/ffmpeg/ffmpeg.exe'
$artifacts = Join-Path $root 'artifacts'
if (-not (Test-Path $exe)) { throw "App fehlt unter $exe – zuerst dotnet build CctvTray.slnx -c Debug" }
if (-not (Test-Path (Join-Path $clips 'tiny-box/index.m3u8'))) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'make-motion-clips.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'make-motion-clips.ps1 fehlgeschlagen' }
}
# Instanzen sind je CCTVTRAY_HOME getrennt; nur eine laufende Instanz dieses Builds stört.
$exePath = (Resolve-Path $exe).Path
if (Get-Process CCTVTray -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exePath }) { throw 'Es läuft bereits eine Instanz dieses Builds.' }

Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class JobCheck {
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool IsProcessInJob(IntPtr process, IntPtr job, out bool result);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
    public static bool InJob(int pid) {
        IntPtr h = OpenProcess(0x1000, false, pid);
        if (h == IntPtr.Zero) return false;
        try { bool r; return IsProcessInJob(h, IntPtr.Zero, out r) && r; } finally { CloseHandle(h); }
    }
}
'@

$results = New-Object System.Collections.Generic.List[object]
function Check([string]$name, [bool]$ok, [string]$detail) {
    $results.Add([pscustomobject]@{ Name = $name; Ok = $ok; Detail = $detail })
    Write-Host ("[{0}] {1}: {2}" -f $(if ($ok) { 'OK ' } else { 'FAIL' }), $name, $detail)
}

function NewHome([string]$tag) {
    $dir = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-motion-$tag-$PID"
    Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $dir | Out-Null
    $dir
}

$clipNames = @('still-noise', 'light-ramp', 'moving-box', 'small-box', 'tiny-box', 'zone-only', 'two-phases', 'fmp4-box', 'snow', 'snow-night', 'snow-goat')
$cameras = @($clipNames + 'offline' | ForEach-Object {
    # Kein „$zones = if …“: PowerShell entrollt das Array dabei zu $null bzw. zum einzelnen Element.
    $zones = @()
    if ($_ -eq 'zone-only') { $zones = @(@{ x = 0; y = 0; width = 0.35; height = 0.35 }) }
    [ordered]@{
        id = [guid]::NewGuid().ToString(); name = $_; streamUrl = "http://127.0.0.1:$Port/$_/live.m3u8"; enabled = $true
        motion = [ordered]@{ enabled = $true; sensitivity = $(if ($_ -in 'tiny-box', 'snow', 'snow-night', 'snow-goat') { 10 } else { 5 }); ignoreZones = $zones }
    }
})

function WriteSettings([string]$dir, [bool]$global, [string[]]$off = @(), $list = $cameras, [bool]$autoOpen = $false) {
    foreach ($c in $list) { $c.motion.enabled = -not ($off -contains $c.name) }
    # A–F prüfen die Erkennung bei geschlossenem Flyout: automatisches Öffnen dort aus.
    [ordered]@{ schemaVersion = 2; cameras = @($list); motion = [ordered]@{ enabled = $global; autoOpen = $autoOpen } } |
        ConvertTo-Json -Depth 8 | Set-Content -Path (Join-Path $dir 'settings.json') -Encoding UTF8
}

function ReadLog([string]$dir) {
    $text = ''
    Get-ChildItem (Join-Path $dir 'logs') -Filter '*.log' -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object {
        $s = [System.IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
        try { $text += (New-Object System.IO.StreamReader($s)).ReadToEnd() } finally { $s.Dispose() }
    }
    $text
}

function LogLines([string]$dir, [string]$pattern) { @((ReadLog $dir) -split "`n" | Where-Object { $_ -match $pattern }) }

function LogTime([string]$line) {
    [DateTimeOffset]::ParseExact((($line -split ' ')[0..2] -join ' '), 'yyyy-MM-dd HH:mm:ss.fff zzz', [Globalization.CultureInfo]::InvariantCulture)
}

function WaitLog([string]$dir, [string]$pattern, [int]$seconds, [int]$count = 1) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        $lines = LogLines $dir $pattern
        if ($lines.Count -ge $count) { return $lines }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw "Log-Eintrag '$pattern' ($count×) nicht binnen $seconds s gefunden"
}

function FfmpegChildren([int]$appId) {
    @(Get-CimInstance Win32_Process -Filter "Name = 'ffmpeg.exe' AND ParentProcessId = $appId" | ForEach-Object { [int]$_.ProcessId })
}

function DecoderPid([string]$dir, [string]$camera) {
    $line = LogLines $dir "Bewegung ${camera}: Dekoder gestartet \(PID \d+" | Select-Object -Last 1
    if (-not $line) { return $null }
    [int]([regex]::Match($line, 'PID (\d+)').Groups[1].Value)
}

function Signal([string]$dir, [string]$argument) {
    $env:CCTVTRAY_HOME = $dir
    Start-Process -FilePath $exe -ArgumentList $argument -Wait
    $env:CCTVTRAY_HOME = $null
}

function Events([string]$dir) {
    $index = Join-Path $dir 'Bewegung/events.jsonl'
    $byId = [ordered]@{}
    if (Test-Path $index) {
        foreach ($line in Get-Content $index -Encoding UTF8) {
            if ($line.Trim()) { $e = $line | ConvertFrom-Json; $byId[$e.id] = $e }
        }
    }
    @($byId.Values)
}

function RunFfmpeg([string[]]$arguments) {
    # Start-Process statt & … 2>&1: stderr eines Programms wird mit ErrorActionPreference Stop sonst zur Ausnahme.
    $err = [System.IO.Path]::GetTempFileName(); $out = [System.IO.Path]::GetTempFileName()
    try {
        $p = Start-Process -FilePath $ffmpeg -ArgumentList $arguments -NoNewWindow -Wait -PassThru -RedirectStandardError $err -RedirectStandardOutput $out
        [pscustomobject]@{ Code = $p.ExitCode; Error = [System.IO.File]::ReadAllText($err) }
    }
    finally { Remove-Item $err, $out -ErrorAction SilentlyContinue }
}

function ClipInfo([string]$path) {
    # ffmpeg -i ohne Ausgabe endet mit Code 1; die Angaben stehen auf stderr.
    $text = (RunFfmpeg @('-hide_banner', '-i', "`"$path`"")).Error
    $m = [regex]::Match($text, 'Duration: (\d+):(\d+):([\d.]+)')
    $seconds = if ($m.Success) { [int]$m.Groups[1].Value * 3600 + [int]$m.Groups[2].Value * 60 + [double]::Parse($m.Groups[3].Value, [Globalization.CultureInfo]::InvariantCulture) } else { 0 }
    # faststart: moov steht vor mdat (Windows Media Player spielt dann ohne Nachladen ab).
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $ascii = [System.Text.Encoding]::ASCII.GetString($bytes, 0, [math]::Min($bytes.Length, 1MB))
    $moov = $ascii.IndexOf('moov'); $mdat = $ascii.IndexOf('mdat')
    [pscustomobject]@{
        Text = $text.Trim(); Duration = $seconds; H264 = $text -match 'Video: h264'
        Faststart = $moov -ge 0 -and ($mdat -lt 0 -or $moov -lt $mdat)
    }
}

function MotionInClip([string]$path) {
    # Erstes Bild mit Bildwechsel (Rechteck erscheint) gegenüber Bild 0; showinfo nennt pts_time.
    $text = (RunFfmpeg @('-hide_banner', '-i', "`"$path`"", '-vf', "select='eq(n\,0)+gt(scene\,0.005)',showinfo", '-f', 'null', '-')).Error
    $times = @([regex]::Matches($text, 'pts_time:([\d.]+)') | ForEach-Object { [double]::Parse($_.Groups[1].Value, [Globalization.CultureInfo]::InvariantCulture) })
    if ($times.Count -lt 2) { return [double]::NaN }
    $times[1] - $times[0]
}

function CheckClip([string]$name) {
    # Clips (CCTV-0049): Remux ohne Neukodierung, two-phases 13–20 s, Spur passend zur Bewegung im Clip.
    $deadline = (Get-Date).AddSeconds(10)
    do {
        $e = @(Events $home_ | Where-Object { $_.cameraName -eq $name -and $_.clipFile }) | Select-Object -First 1
        if (-not $e) { Start-Sleep -Milliseconds 250 }
    } while (-not $e -and (Get-Date) -lt $deadline)
    if (-not $e) { Check "Clip $name" $false 'kein Ereignis mit clipFile'; return }
    $path = Join-Path $home_ "Bewegung/$($e.clipFile)"
    if (-not (Test-Path $path)) { Check "Clip $name" $false "$path fehlt"; return }
    $info = ClipInfo $path
    $decode = RunFfmpeg @('-v', 'error', '-i', "`"$path`"", '-f', 'null', '-')
    $errors = $decode.Error.Trim()
    $durationOk = [math]::Abs($info.Duration * 1000 - $e.clipDurationMs) -le 500
    $range = if ($name -eq 'two-phases') { $info.Duration -ge 13 -and $info.Duration -le 20 } else { $info.Duration -gt 0 }
    Check "Clip $name" ($range -and $durationOk -and $decode.Code -eq 0 -and -not $errors -and $info.H264 -and $info.Faststart) (
        '{0:F2} s (clipDurationMs {1}), dekodiert mit Code {2} {3}, H.264 {4}, moov vor mdat {5}' -f $info.Duration, $e.clipDurationMs, $decode.Code, $(if ($errors) { $errors } else { 'ohne Fehler' }), $info.H264, $info.Faststart)
    if ($name -ne 'two-phases') { return }
    Set-Content -Path (Join-Path $artifacts 'verify-motion-clip.txt') -Value $info.Text -Encoding UTF8
    $track = Get-Content (Join-Path $home_ "Bewegung/$($e.trackFile)") -Raw | ConvertFrom-Json
    $first = if ($track.points.Count -gt 0) { $track.points[0].offsetMs / 1000 } else { [double]::NaN }
    $visible = MotionInClip $path
    Check 'Spur two-phases' ([math]::Abs($first - 5) -le 1 -and [math]::Abs($first - $visible) -le 0.5) (
        'erster Rahmen bei {0:F1} s Clipzeit (5 ± 1), Bewegung im Clip ab {1:F2} s, {2} Punkte' -f $first, $visible, $track.points.Count)
}

# ---------------------------------------------------------------- A: Erkennung
$home_ = NewHome 'main'
WriteSettings $home_ $true
$env:CCTVTRAY_HOME = $home_
$app = Start-Process -FilePath $exe -ArgumentList @('--dev-serve-folder', $clips, '--dev-serve-port', $Port) -PassThru
$env:CCTVTRAY_HOME = $null
try {
    # @(…): Ein einzelnes Ergebnis entrollt PowerShell sonst zum String.
    $starts = @(WaitLog $home_ 'dev-serve-folder: Clipstart' 60 $clipNames.Count)
    $clipStart = @{}
    foreach ($line in $starts) { $clipStart[[regex]::Match($line, 'Clipstart (\S+)').Groups[1].Value.Trim()] = LogTime $line }
    Write-Host "Clips laufen; Flyout bleibt geschlossen."

    $killAt = $clipStart['still-noise'].AddSeconds(20)
    $wait = ($killAt - [DateTimeOffset]::Now).TotalMilliseconds
    if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]$wait) }
    $victim = DecoderPid $home_ 'still-noise'
    $children = FfmpegChildren $app.Id
    $inJob = @($children | Where-Object { [JobCheck]::InJob($_) })
    Check 'ffmpeg im Job-Objekt' ($children.Count -ge 5 -and $inJob.Count -eq $children.Count) "$($inJob.Count) von $($children.Count) Dekodern"
    Stop-Process -Id $victim -Force
    $killedAt = [DateTimeOffset]::Now
    Write-Host "Dekoder von still-noise (PID $victim) abgeschossen; warte auf das Ende von two-phases …"

    $end = $clipStart['two-phases'].AddSeconds(55 + 10)
    $wait = ($end - [DateTimeOffset]::Now).TotalMilliseconds
    if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]$wait) }

    $events = Events $home_
    $expect = [ordered]@{ 'moving-box' = '>=1'; 'fmp4-box' = '>=1'; 'small-box' = '>=1'; 'tiny-box' = '>=1'; 'two-phases' = '1'; 'still-noise' = '0'; 'light-ramp' = '0'; 'zone-only' = '0'; 'snow' = '0'; 'snow-night' = '0'; 'snow-goat' = '>=1'; 'offline' = '0' }
    foreach ($name in $expect.Keys) {
        $count = @($events | Where-Object { $_.cameraName -eq $name }).Count
        $ok = if ($expect[$name] -eq '>=1') { $count -ge 1 } else { $count -eq [int]$expect[$name] }
        Check "Ereignisse $name" $ok "$count (erwartet $($expect[$name]))"
    }

    $two = @($events | Where-Object { $_.cameraName -eq 'two-phases' }) | Select-Object -First 1
    if ($two) {
        $offset = ([DateTimeOffset]::Parse($two.startUtc) - $clipStart['two-phases']).TotalSeconds
        Check 'two-phases Beginn' ([math]::Abs($offset - 10) -le 3) ('{0:F1} s nach Clipstart (10 ± 3)' -f $offset)
        Check 'two-phases Ende' ($null -ne $two.endUtc) "Ende $($two.endUtc)"
    }

    foreach ($e in $events) {
        $image = if ($e.imageFile) { Join-Path $home_ "Bewegung/$($e.imageFile)" } else { $null }
        $thumb = if ($e.thumbFile) { Join-Path $home_ "Bewegung/$($e.thumbFile)" } else { $null }
        $detail = 'fehlt'; $ok = $false
        if ($image -and $thumb -and (Test-Path $image) -and (Test-Path $thumb)) {
            $i = [System.Drawing.Image]::FromFile($image); $t = [System.Drawing.Image]::FromFile($thumb)
            $ok = $i.Width -eq 1280 -and $i.Height -eq 720 -and $t.Width -eq 320
            $detail = "$($i.Width)×$($i.Height), Vorschau $($t.Width)×$($t.Height)"
            $i.Dispose(); $t.Dispose()
        }
        Check "Bilder $($e.cameraName) $($e.startUtc)" $ok $detail
    }

    # two-phases endet von selbst; moving-box und fmp4-box bewegen sich bis zum Clipende, ihr Ereignis und damit
    # ihr Clip enden erst mit der Pipeline (B bzw. C).
    CheckClip 'two-phases'

    foreach ($line in LogLines $home_ ': Beginn [0-9a-f-]{36} ') {
        $camera = [regex]::Match($line, 'Bewegung (\S+): Beginn').Groups[1].Value
        $seq = [regex]::Match($line, 'Segment (\d+) ').Groups[1].Value
        $reported = [double]([regex]::Match($line, '(\d+) ms seit Segment-Eintreffen').Groups[1].Value)
        $arrival = LogLines $home_ "Bewegung ${camera}: Segment $seq eingetroffen" | Select-Object -Last 1
        $measured = if ($arrival) { ((LogTime $line) - (LogTime $arrival)).TotalMilliseconds } else { [double]::NaN }
        Check "Verzögerung $camera" ($reported -le 3000 -and $measured -le 3000) ('{0:F0} ms gemeldet, {1:F0} ms laut Log-Zeitstempel (≤ 3000)' -f $reported, $measured)
    }

    $lost = LogLines $home_ "Bewegung still-noise: Dekoder \(PID $victim\) unerwartet beendet"
    $restarted = @(LogLines $home_ 'Bewegung still-noise: Dekoder gestartet' | Where-Object { (LogTime $_) -gt $killedAt })
    Check 'Absturz erkannt und neu gestartet' ($lost.Count -eq 1 -and $restarted.Count -ge 1) "$($lost.Count) Meldung, $($restarted.Count) Neustart(s)"
    $others = @(LogLines $home_ 'Pipeline unterbrochen' | Where-Object { $_ -notmatch 'Bewegung (still-noise|offline):' })
    Check 'Andere Kameras unbeeinträchtigt' ($others.Count -eq 0) "$($others.Count) Unterbrechungen anderer Kameras"
    $offline = LogLines $home_ 'Bewegung offline: Pipeline unterbrochen \(Playlist nicht verfügbar'
    Check 'Offline-Kamera mit Backoff' ($offline.Count -ge 2) "$($offline.Count) Versuche, kein Ereignis"

    # ------------------------------------------------------------ B: eine Kamera aus
    $boxPid = DecoderPid $home_ 'moving-box'
    WriteSettings $home_ $true @('moving-box')
    Signal $home_ '--dev-reload-config'
    $stopped = @(WaitLog $home_ 'Bewegung moving-box: Pipeline gestoppt nach' 10)
    $reload = LogLines $home_ 'Kameras aus .* geladen' | Select-Object -Last 1
    $ms = ((LogTime $stopped[-1]) - (LogTime $reload)).TotalMilliseconds
    $gone = -not (Get-Process -Id $boxPid -ErrorAction SilentlyContinue)
    Check 'Erkennung einer Kamera aus' ($ms -le 3000 -and $gone) ('{0:F0} ms bis Pipeline gestoppt, ffmpeg {1} beendet: {2}' -f $ms, $boxPid, $gone)
    CheckClip 'moving-box'

    # ------------------------------------------------------------ C: globaler Schalter aus
    $before = FfmpegChildren $app.Id
    WriteSettings $home_ $false
    Signal $home_ '--dev-reload-config'
    $reloadAt = [DateTimeOffset]::Now
    WaitLog $home_ "\(Settings: 0 gestartet, $($cameras.Count - 1) gestoppt\)" 10 | Out-Null
    $reload = LogLines $home_ 'Kameras aus .* geladen' | Select-Object -Last 1
    $lastStop = LogLines $home_ 'Pipeline gestoppt nach' | Select-Object -Last 1
    $ms = ((LogTime $lastStop) - (LogTime $reload)).TotalMilliseconds
    $left = FfmpegChildren $app.Id
    Check 'Globaler Schalter aus' ($ms -le 3000 -and $left.Count -eq 0) ('{0:F0} ms bis zur letzten Pipeline, ffmpeg vorher {1}, nachher {2}' -f $ms, $before.Count, $left.Count)
    CheckClip 'fmp4-box'

    # ------------------------------------------------------------ D: Standby / Resume
    WriteSettings $home_ $true
    Signal $home_ '--dev-reload-config'
    WaitLog $home_ "\(Settings: $($cameras.Count) gestartet" 10 | Out-Null
    Signal $home_ '--dev-motion-suspend'
    WaitLog $home_ "\(Standby \(simuliert\): 0 gestartet, $($cameras.Count) gestoppt\)" 10 | Out-Null
    Start-Sleep -Seconds 1
    $suspended = FfmpegChildren $app.Id
    Signal $home_ '--dev-motion-resume'
    WaitLog $home_ "\(Standby beendet \(simuliert\): $($cameras.Count) gestartet" 10 | Out-Null
    Check 'Standby stoppt, Resume startet neu' ($suspended.Count -eq 0) "ffmpeg im Standby: $($suspended.Count), danach $($cameras.Count) Pipelines gestartet"

    # ------------------------------------------------------------ E: App hart beenden
    WaitLog $home_ 'Dekoder gestartet' 15 | Out-Null
    Start-Sleep -Seconds 2
    $orphans = FfmpegChildren $app.Id
    Stop-Process -Id $app.Id -Force
    Start-Sleep -Seconds 3
    $alive = @($orphans | Where-Object { Get-Process -Id $_ -ErrorAction SilentlyContinue })
    Check 'Job-Objekt beendet ffmpeg mit der App' ($orphans.Count -gt 0 -and $alive.Count -eq 0) "$($orphans.Count) ffmpeg vor dem Kill, $($alive.Count) danach"
}
finally {
    if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
}

# ---------------------------------------------------------------- F: ohne ffmpeg
$noHome = NewHome 'noffmpeg'
WriteSettings $noHome $true
$env:CCTVTRAY_HOME = $noHome
$app2 = Start-Process -FilePath $exe -ArgumentList @('--dev-motion-no-ffmpeg', '--dev-serve-folder', $clips, '--dev-serve-port', $Port) -PassThru
$env:CCTVTRAY_HOME = $null
try {
    $hint = @(WaitLog $noHome 'Bewegungserkennung aus: ffmpeg fehlt' 30)
    Start-Sleep -Seconds 5
    $decoders = LogLines $noHome 'Dekoder gestartet'
    Check 'Ohne ffmpeg bleibt die Erkennung aus' ($hint.Count -eq 1 -and $decoders.Count -eq 0 -and (FfmpegChildren $app2.Id).Count -eq 0) "Log-Hinweis $($hint.Count)×, Dekoder $($decoders.Count)"
    Signal $noHome '--dev-exit'
    if (-not $app2.WaitForExit(10000)) { Stop-Process -Id $app2.Id -Force }
}
finally {
    if (-not $app2.HasExited) { Stop-Process -Id $app2.Id -Force -ErrorAction SilentlyContinue }
}

# ---------------------------------------------------------------- G: Monitor springt auf (two-phases)
$openHome = NewHome 'open'
$single = @($cameras | Where-Object { $_.name -eq 'two-phases' })
WriteSettings $openHome $true @() $single $true
$env:CCTVTRAY_HOME = $openHome
$app3 = Start-Process -FilePath $exe -ArgumentList @('--dev-serve-folder', $clips, '--dev-serve-port', $Port) -PassThru
$env:CCTVTRAY_HOME = $null
try {
    $shown = @(WaitLog $openHome 'Flyout shown without activation' 60)
    Check 'Öffnet ohne Fokuswechsel' ($shown[0] -match 'unverändert True') ([regex]::Match($shown[0], 'Vordergrund .*').Value.Trim())
    $begin = LogLines $openHome 'Bewegung two-phases: Beginn' | Select-Object -First 1
    $marked = @(WaitLog $openHome 'monitor: motion on channel=1' 30)
    $single1 = @(WaitLog $openHome 'monitor: view single channel=1' 30)
    $ms = ((LogTime $marked[0]) - (LogTime $begin)).TotalMilliseconds
    # Enthält den ersten Start der WebView, daher ohne Grenze; die Grenze prüft H bei offenem Raster.
    Check 'Kachel markiert, Einzelansicht' ($single1.Count -ge 1) ('{0:F0} ms von Ereignis bis Markierung (inkl. WebView-Start)' -f $ms)
    Start-Sleep -Seconds 2
    $capture = Join-Path $openHome 'motion.png'
    Signal $openHome '--dev-motion-capture'
    WaitLog $openHome 'dev-motion-capture: .* gespeichert' 15 | Out-Null
    Copy-Item $capture (Join-Path $artifacts 'motion-marked.png') -Force
    Check 'Screenshot' (Test-Path (Join-Path $artifacts 'motion-marked.png')) 'artifacts/motion-marked.png'
    $ended = @(WaitLog $openHome 'monitor: motion off channel=1' 30)
    $hidden = @(WaitLog $openHome 'Flyout hidden' 60)
    $quiet = ((LogTime $hidden[0]) - (LogTime $ended[0])).TotalSeconds
    Check 'Schließt nach 30 s Ruhe' ([math]::Abs($quiet - 30) -le 2) ('{0:F1} s nach Ende der Markierung' -f $quiet)
    Signal $openHome '--dev-exit'
    if (-not $app3.WaitForExit(10000)) { Stop-Process -Id $app3.Id -Force }
}
catch {
    Check 'Monitor springt auf' $false $_.Exception.Message
}
finally {
    if (-not $app3.HasExited) { Stop-Process -Id $app3.Id -Force -ErrorAction SilentlyContinue }
}

# ---------------------------------------------------------------- H: offenes Raster, Bedienung → nur markieren
$gridHome = NewHome 'grid'
$pair = @($cameras | Where-Object { $_.name -in @('still-noise', 'moving-box') })
WriteSettings $gridHome $true @() $pair $true
$env:CCTVTRAY_HOME = $gridHome
$app4 = Start-Process -FilePath $exe -ArgumentList @('--dev-motion-pin', '--dev-serve-folder', $clips, '--dev-serve-port', $Port) -PassThru
$env:CCTVTRAY_HOME = $null
try {
    WaitLog $gridHome 'Flyout-Seite bereit' 60 | Out-Null
    Signal $gridHome '--dev-motion-interact'
    $marked = @(WaitLog $gridHome 'monitor: motion on channel=' 60)
    Signal $gridHome '--dev-motion-interact'
    Start-Sleep -Seconds 3
    $switched = LogLines $gridHome 'Bewegung: Ansicht '
    $views = LogLines $gridHome 'monitor: view single'
    Check 'Bedienung: nur markiert' ($marked.Count -ge 1 -and $switched.Count -eq 0 -and $views.Count -eq 0) "$($marked.Count) Markierung, $($switched.Count) Umschaltbefehle"
    $begin = LogLines $gridHome 'Bewegung moving-box: Beginn' | Select-Object -First 1
    $ms = ((LogTime $marked[0]) - (LogTime $begin)).TotalMilliseconds
    Check 'Ereignis → Markierung' ($ms -ge 0 -and $ms -le 3000) ('{0:F0} ms (≤ 3000)' -f $ms)
    Signal $gridHome '--dev-exit'
    if (-not $app4.WaitForExit(10000)) { Stop-Process -Id $app4.Id -Force }
}
catch {
    Check 'Offenes Raster mit Bedienung' $false $_.Exception.Message
}
finally {
    if (-not $app4.HasExited) { Stop-Process -Id $app4.Id -Force -ErrorAction SilentlyContinue }
}

$failed = @($results | Where-Object { -not $_.Ok })
$md = @('| Prüfung | Ergebnis | Detail |', '|---|---|---|') + @($results | ForEach-Object {
    '| {0} | {1} | {2} |' -f $_.Name, $(if ($_.Ok) { 'OK' } else { 'FAIL' }), $_.Detail
}) -join "`n"
Set-Content -Path (Join-Path $artifacts 'verify-motion.md') -Value $md -Encoding UTF8
Write-Host ''
Write-Host $md
Write-Host ($(if ($failed.Count -eq 0) { 'PASS' } else { "FAIL ($($failed.Count))" }))
if ($failed.Count -eq 0) {
    Remove-Item -Recurse -Force $home_, $noHome, $openHome, $gridHome -ErrorAction SilentlyContinue
} else {
    Write-Host "Logs: $home_\logs"
}
exit ($(if ($failed.Count -eq 0) { 0 } else { 1 }))
