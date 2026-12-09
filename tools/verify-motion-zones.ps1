<#
.SYNOPSIS
    Prüft Abschnitt „Bewegung“ im Kameradialog und den Zonen-Editor per UI Automation (specs/003 US3, FR-201).

.DESCRIPTION
    Voraussetzung: dotnet build CctvTray.slnx -c Debug, tools/fetch-ffmpeg.ps1. Fehlen die Clips, ruft das Skript
    tools/make-motion-clips.ps1 auf. Jedes Szenario mit eigenem CCTVTRAY_HOME:

      A  Kamera zone-only (Bewegung nur oben links) mit Erkennung an, ohne Zonen; die App liefert den Clip selbst aus
         (--dev-serve-folder). Nach dem ersten Ereignis: Kamera bearbeiten → „Zonen bearbeiten…“ → Standbild laden,
         Zone oben links aufziehen (--dev-zone-drag: dieselbe Drücken/Ziehen/Loslassen-Logik wie die Maus, weil
         gepostete Mausnachrichten WPF nicht erreichen und SendInput die echte Maus bewegen würde), Screenshot nach
         artifacts/zone-editor.png, Übernehmen, Speichern, Speichern. Danach: Zone relativ 0–1 in settings.json,
         Pipeline ohne Neustart neu eingestellt, bis zum Clipende kein weiteres Ereignis.
      B  Fünf überwachte Kameras: Lasthinweis sichtbar; neue Kamera: „Bewegung erkennen“ aus, Empfindlichkeit 5,
         keine Zonen; Zonen-Editor bei Offline-Kamera: Fehlermeldung mit „Erneut versuchen“; Abbrechen verwirft.
      C  Ohne ffmpeg (--dev-motion-no-ffmpeg): Abschnitt gesperrt, Hinweis sichtbar.

    Ergebnis: Tabelle auf der Konsole und in artifacts/verify-motion-zones.md; Exit-Code 0, wenn alles erfüllt ist.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/verify-motion-zones.ps1
#>
[CmdletBinding()]
param(
    [int]$Port = 47132
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe'
$clips = Join-Path $root 'artifacts/motion-clips'
$artifacts = Join-Path $root 'artifacts'
if (-not (Test-Path $exe)) { throw "App fehlt unter $exe – zuerst dotnet build CctvTray.slnx -c Debug" }
if (-not (Test-Path (Join-Path $clips 'zone-only/index.m3u8'))) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'make-motion-clips.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'make-motion-clips.ps1 fehlgeschlagen' }
}
$exePath = (Resolve-Path $exe).Path
if (Get-Process CCTVTray -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exePath }) { throw 'Es läuft bereits eine Instanz dieses Builds.' }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type -Namespace Native -Name Win32 -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool SetProcessDPIAware();
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool PrintWindow(System.IntPtr hwnd, System.IntPtr hdc, uint flags);
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool GetWindowRect(System.IntPtr hwnd, out RECT rect);
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct RECT { public int Left, Top, Right, Bottom; }
'@
[Native.Win32]::SetProcessDPIAware() | Out-Null

$results = New-Object System.Collections.Generic.List[object]
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    $results.Add([pscustomobject]@{ Name = $name; Ok = $ok; Detail = $detail })
    Write-Host ("[{0}] {1}: {2}" -f $(if ($ok) { 'OK ' } else { 'FAIL' }), $name, $detail)
}

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]

function Find($parent, [string]$id, [int]$seconds = 15) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id)
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        $el = $parent.FindFirst($Scope::Descendants, $cond)
        if ($el) { return $el }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw "Element '$id' nicht gefunden"
}

function FindWindow([int]$processId, [string]$id, [int]$seconds = 30) {
    $cond = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $processId)),
        (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id)))
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        $el = $AE::RootElement.FindFirst($Scope::Descendants, $cond)
        if ($el) { return $el }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw "Fenster '$id' nicht gefunden"
}

function Click($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Toggled($el) { $el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On' }
function RangeValue($el) { $el.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).Current.Value }
function Visible($parent, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id)
    $el = $parent.FindFirst($Scope::Descendants, $cond)
    $el -and -not $el.Current.IsOffscreen
}

function SelectRow($window, [int]$index) {
    $list = Find $window 'CameraList'
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::DataItem)
    $items = $list.FindAll($Scope::Children, $cond)
    $items[$index].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
}

function Shot($window, [string]$path) {
    $hwnd = [System.IntPtr]$window.Current.NativeWindowHandle
    $rect = New-Object Native.Win32+RECT
    [Native.Win32]::GetWindowRect($hwnd, [ref]$rect) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($rect.Right - $rect.Left), ($rect.Bottom - $rect.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    [Native.Win32]::PrintWindow($hwnd, $hdc, 2) | Out-Null   # PW_RENDERFULLCONTENT
    $g.ReleaseHdc($hdc); $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}

function NewHome([string]$tag) {
    $dir = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-zones-$tag-$PID"
    Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $dir | Out-Null
    $dir
}

function Cam([string]$name, [string]$url, [bool]$motion) {
    [ordered]@{
        id = [guid]::NewGuid().ToString(); name = $name; streamUrl = $url; enabled = $true
        motion = [ordered]@{ enabled = $motion; sensitivity = 5; ignoreZones = @() }
    }
}

function WriteSettings([string]$dir, $cameras, [bool]$global) {
    [ordered]@{ schemaVersion = 2; cameras = @($cameras); motion = [ordered]@{ enabled = $global; autoOpen = $false } } |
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

function StartApp([string]$dir, [string[]]$flags) {
    $env:CCTVTRAY_HOME = $dir
    $p = Start-Process -FilePath $exe -ArgumentList $flags -PassThru
    $env:CCTVTRAY_HOME = $null
    $p
}

# ---------------------------------------------------------------- A: Zone anlegen, keine Ereignisse mehr
$homeA = NewHome 'main'
WriteSettings $homeA @(Cam 'zone-only' "http://127.0.0.1:$Port/zone-only/live.m3u8" $true) $true
$app = StartApp $homeA @('--dev-cameras', '--dev-zone-drag', '0.005,0.005,0.36,0.36', '--dev-serve-folder', $clips, '--dev-serve-port', $Port)
try {
    $start = @(WaitLog $homeA 'dev-serve-folder: Clipstart zone-only' 60)
    $clipEnd = (LogTime $start[0]).AddSeconds(30)
    $first = @(WaitLog $homeA 'Bewegung zone-only: Beginn' 20)
    Check 'Ereignis ohne Zone' ($first.Count -ge 1) "$($first.Count) Ereignis(se) vor dem Bearbeiten"

    $win = FindWindow $app.Id 'CamerasWindow'
    SelectRow $win 0
    Click (Find $win 'EditButton')
    $edit = FindWindow $app.Id 'CameraEditWindow'
    Check 'Abschnitt Bewegung' ((Toggled (Find $edit 'MotionEnabled')) -and (RangeValue (Find $edit 'Sensitivity')) -eq 5) 'Erkennung an, Empfindlichkeit 5'
    Check 'Zonenzahl vorher' ((Find $edit 'ZoneCount').Current.Name -eq 'Keine Zonen') (Find $edit 'ZoneCount').Current.Name
    Click (Find $edit 'EditZonesButton')
    $zones = FindWindow $app.Id 'ZoneEditorWindow'
    $deadline = (Get-Date).AddSeconds(20)
    while ((Visible $zones 'ZoneLoading') -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 200 }
    Check 'Standbild geladen' (-not (Visible $zones 'ZoneLoading') -and -not (Visible $zones 'ZoneError')) ''
    Start-Sleep -Milliseconds 500
    $status = (Find $zones 'ZoneStatus').Current.Name
    Check 'Zone aufgezogen' ($status -like '1 von 8*') $status
    Shot $zones (Join-Path $artifacts 'zone-editor.png')
    Check 'Screenshot' (Test-Path (Join-Path $artifacts 'zone-editor.png')) 'artifacts/zone-editor.png'
    Click (Find $zones 'ApplyButton')
    Start-Sleep -Milliseconds 300
    Check 'Zonenzahl nach Übernehmen' ((Find $edit 'ZoneCount').Current.Name -eq '1 Zone') (Find $edit 'ZoneCount').Current.Name
    Click (Find $edit 'SaveButton')
    Start-Sleep -Milliseconds 300
    Click (Find $win 'SaveButton')
    $applied = @(WaitLog $homeA 'Bewegung zone-only: Erkennung neu eingestellt ohne Neustart .* 1 Zonen' 10)
    $appliedAt = LogTime $applied[0]
    $saved = (Get-Content (Join-Path $homeA 'settings.json') -Raw | ConvertFrom-Json).cameras[0].motion.ignoreZones
    $z = @($saved)[0]
    $inRange = $z -and $z.x -ge 0 -and $z.y -ge 0 -and ($z.x + $z.width) -le 1 -and ($z.y + $z.height) -le 1 -and $z.width -gt 0.3 -and $z.height -gt 0.3
    Check 'Zone relativ gespeichert' (@($saved).Count -eq 1 -and $inRange) ($z | ConvertTo-Json -Compress)
    $restarts = LogLines $homeA 'Bewegung zone-only: Pipeline gestoppt'
    Check 'Ohne Neustart übernommen' ($restarts.Count -eq 0) ('{0:F1} s vor Clipende, {1} Neustarts' -f ($clipEnd - $appliedAt).TotalSeconds, $restarts.Count)

    $wait = ($clipEnd.AddSeconds(3) - [DateTimeOffset]::Now).TotalMilliseconds
    if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]$wait) }
    $later = @(LogLines $homeA 'Bewegung zone-only: Beginn' | Where-Object { (LogTime $_) -gt $appliedAt })
    Check 'Keine Ereignisse mehr mit Zone' ($later.Count -eq 0 -and ($clipEnd - $appliedAt).TotalSeconds -ge 8) ('{0} neue Ereignisse in {1:F1} s bis Clipende' -f $later.Count, ($clipEnd - $appliedAt).TotalSeconds)
}
catch {
    Check 'Szenario A' $false $_.Exception.Message
}
finally {
    if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
}

# ---------------------------------------------------------------- B: Lasthinweis, Standardwerte, Offline
$homeB = NewHome 'load'
$five = @(1..5 | ForEach-Object { Cam "CAM $_" "http://127.0.0.1:1/cam$_/index.m3u8" $true })
WriteSettings $homeB $five $false
$app = StartApp $homeB @('--dev-cameras')
try {
    $win = FindWindow $app.Id 'CamerasWindow'
    SelectRow $win 0
    Click (Find $win 'EditButton')
    $edit = FindWindow $app.Id 'CameraEditWindow'
    Check 'Lasthinweis bei 5 überwachten Kameras' (Visible $edit 'MotionLoadHint') (Find $edit 'MotionLoadHint').Current.Name
    Click (Find $edit 'EditZonesButton')
    $zones = FindWindow $app.Id 'ZoneEditorWindow'
    Find $zones 'ZoneError' 30 | Out-Null
    $deadline = (Get-Date).AddSeconds(30)
    while (-not (Visible $zones 'RetryButton') -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
    Check 'Offline: Fehlermeldung mit Erneut versuchen' ((Visible $zones 'ZoneError') -and (Visible $zones 'RetryButton')) (Find $zones 'ZoneError').Current.Name
    Click (Find $zones 'CancelButton')
    Start-Sleep -Milliseconds 300
    Click (Find $edit 'CancelButton')
    Start-Sleep -Milliseconds 300

    Click (Find $win 'AddButton')
    $add = FindWindow $app.Id 'CameraEditWindow'
    $defaults = (-not (Toggled (Find $add 'MotionEnabled'))) -and (RangeValue (Find $add 'Sensitivity')) -eq 5 -and (Find $add 'ZoneCount').Current.Name -eq 'Keine Zonen'
    Check 'Neue Kamera: Standardwerte' $defaults 'aus, 5, keine Zonen'
    Click (Find $add 'CancelButton')
}
catch {
    Check 'Szenario B' $false $_.Exception.Message
}
finally {
    if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
}

# ---------------------------------------------------------------- C: ohne ffmpeg
$homeC = NewHome 'noffmpeg'
WriteSettings $homeC @(Cam 'CAM 1' 'http://127.0.0.1:1/cam1/index.m3u8' $false) $false
$app = StartApp $homeC @('--dev-cameras', '--dev-motion-no-ffmpeg')
try {
    $win = FindWindow $app.Id 'CamerasWindow'
    SelectRow $win 0
    Click (Find $win 'EditButton')
    $edit = FindWindow $app.Id 'CameraEditWindow'
    # Panels haben kein UIA-Element; die Sperre zeigt sich an den Bedienelementen des Abschnitts.
    $locked = -not (Find $edit 'MotionEnabled').Current.IsEnabled -and -not (Find $edit 'EditZonesButton').Current.IsEnabled
    Check 'Ohne ffmpeg: Abschnitt gesperrt mit Hinweis' ($locked -and (Visible $edit 'MotionUnavailableHint')) (Find $edit 'MotionUnavailableHint').Current.Name
    Click (Find $edit 'CancelButton')
}
catch {
    Check 'Szenario C' $false $_.Exception.Message
}
finally {
    if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
}

$failed = @($results | Where-Object { -not $_.Ok })
$md = @('| Prüfung | Ergebnis | Detail |', '|---|---|---|') + @($results | ForEach-Object {
    '| {0} | {1} | {2} |' -f $_.Name, $(if ($_.Ok) { 'OK' } else { 'FAIL' }), $_.Detail
}) -join "`n"
Set-Content -Path (Join-Path $artifacts 'verify-motion-zones.md') -Value $md -Encoding UTF8
Write-Host ''
Write-Host $md
Write-Host ($(if ($failed.Count -eq 0) { 'PASS' } else { "FAIL ($($failed.Count))" }))
if ($failed.Count -eq 0) {
    Remove-Item -Recurse -Force $homeA, $homeB, $homeC -ErrorAction SilentlyContinue
} else {
    Write-Host "Logs: $homeA\logs"
}
exit ($(if ($failed.Count -eq 0) { 0 } else { 1 }))
