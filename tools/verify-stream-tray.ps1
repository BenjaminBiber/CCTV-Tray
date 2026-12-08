# Prüft Live-Hinweis im Tray (specs/002-eigener-stream: FR-108): Icon/Tooltip/Menü-Zustand über Log-Zeilen und Screenshot.
# Voraussetzung: powershell -File tools/fetch-ffmpeg.ps1 und dotnet build CctvTray.slnx -c Debug; keine CCTV-Tray-Instanz läuft.
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/verify-stream-tray.ps1 [-Port 47124] [-Exe <pfad>]
# Ablauf mit eigenem CCTVTRAY_HOME (Token und Port fest in settings.json):
#   1. App mit --dev-stream-testsrc --dev-stream-start: Log `tray stream state=live viewers=0` und Tooltip `Sendet (0 Zuschauer)`.
#   2. Ein Zuschauer ruft die Playlist ab: `tray stream state=live viewers=1` binnen 15 s, Tooltip `Sendet (1 Zuschauer)`.
#   3. Screenshot des Taskleistenbereichs (rechts unten, mit geöffnetem Überlauf-Fenster) nach artifacts/tray-live.png.
#   4. --dev-stream-stop: `tray stream state=stopped` und Tooltip wieder `CCTV Tray – 0 Kameras (0 live)`.
#   5. Neustart der Sendung, ffmpeg von außen beenden: `tray stream state=failed` und Benachrichtigung (Log `Sendung ausgefallen`).
# Ergebnis: PASS/FAIL je Prüfung, Tabelle in artifacts/verify-stream-tray.md, Exit-Code 0 bei Erfolg.
param(
    [int]$Port = 47124,
    [string]$Exe = ''
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
Add-Type -Namespace Shot -Name Native -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();'
[Shot.Native]::SetProcessDPIAware() | Out-Null

$root = Split-Path -Parent $PSScriptRoot
if (-not $Exe) { $Exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe' }
$ffmpeg = Join-Path (Split-Path -Parent $Exe) 'Tools/ffmpeg/ffmpeg.exe'
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force $artifacts | Out-Null

if (-not (Test-Path $Exe)) { throw "App fehlt: $Exe (zuerst dotnet build)" }
if (-not (Test-Path $ffmpeg)) { throw "ffmpeg fehlt: $ffmpeg (zuerst tools/fetch-ffmpeg.ps1)" }
if (Get-Process CCTVTray -ErrorAction SilentlyContinue) { throw 'Es läuft bereits eine CCTV-Tray-Instanz; sie würde die Prüf-Argumente empfangen.' }

$home_ = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-verify-tray-$PID"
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

function LogLines([string]$pattern) { @((ReadLog) -split "`n" | Where-Object { $_ -match $pattern }) }

function WaitFor([scriptblock]$condition, [double]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 100
    } while ((Get-Date) -lt $deadline)
    return [bool](& $condition)
}

function StartApp([string[]]$arguments) {
    $env:CCTVTRAY_HOME = $home_
    try { Start-Process -FilePath $Exe -ArgumentList $arguments -PassThru } finally { $env:CCTVTRAY_HOME = $null }
}

# Öffnet (per UI Automation, ohne Tastendruck) den Überlauf-Bereich der Taskleiste, damit auch ein ausgeblendetes Icon sichtbar ist.
function ToggleOverflow {
    $ae = [System.Windows.Automation.AutomationElement]
    $cond = New-Object System.Windows.Automation.PropertyCondition($ae::AutomationIdProperty, 'SystemTrayIcon')
    $chevron = $ae::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if ($chevron) {
        try {
            $chevron.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            Start-Sleep -Milliseconds 1000
            return $true
        } catch { return $false }
    }
    return $false
}

function CaptureTaskbar([string]$path) {
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $width = [Math]::Min(640, $screen.Width)
    $height = [Math]::Min(300, $screen.Height)
    $bmp = New-Object System.Drawing.Bitmap $width, $height
    try {
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        try { $g.CopyFromScreen($screen.Right - $width, $screen.Bottom - $height, 0, 0, $bmp.Size) } finally { $g.Dispose() }
        $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $bmp.Dispose() }
}

$app = $null
try {
    $app = StartApp @('--dev-stream-testsrc', '--dev-stream-start')
    $live0 = WaitFor { (LogLines 'tray stream state=live viewers=0').Count -gt 0 } 30
    Check 'Live: Log-Zeile' $live0 ((LogLines 'tray stream state=live') | Select-Object -First 1)
    Check 'Live: Tooltip' (WaitFor { (LogLines 'Tooltip: CCTV Tray . Sendet \(0 Zuschauer\)').Count -gt 0 } 5) 'Sendet (0 Zuschauer)'

    $started = Get-Date
    try { Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 5 | Out-Null } catch { }
    $viewers = WaitFor { (LogLines 'tray stream state=live viewers=1').Count -gt 0 } 15
    Check 'Zuschauer: Log-Zeile binnen 15 s' $viewers ('nach {0:N1} s' -f ((Get-Date) - $started).TotalSeconds)
    Check 'Zuschauer: Tooltip' (WaitFor { (LogLines 'Tooltip: CCTV Tray . Sendet \(1 Zuschauer\)').Count -gt 0 } 3) 'Sendet (1 Zuschauer)'

    $opened = ToggleOverflow
    $shot = Join-Path $artifacts 'tray-live.png'
    CaptureTaskbar $shot
    if ($opened) { ToggleOverflow | Out-Null }
    Check 'Screenshot Taskleistenbereich' (Test-Path $shot) "artifacts/tray-live.png (Überlauf geöffnet: $opened)"

    $stopper = StartApp @('--dev-stream-stop')
    $stopper.WaitForExit(10000) | Out-Null
    $stopped = WaitFor { (LogLines 'tray stream state=stopped').Count -gt 0 } 10
    Check 'Stopp: Log-Zeile' $stopped ((LogLines 'tray stream state=stopped') | Select-Object -Last 1)
    Check 'Stopp: Tooltip wie vorher' (WaitFor { (LogLines 'Tooltip: CCTV Tray . 0 Kameras \(0 live\)').Count -gt 0 } 3) '0 Kameras (0 live)'

    # 5. Encoder von außen beenden: Failed mit Benachrichtigung (Log „Sendung ausgefallen“), Icon und Menü sofort zurück.
    $before = (LogLines 'tray stream state=live viewers=0').Count
    $starter = StartApp @('--dev-stream-start')
    $starter.WaitForExit(10000) | Out-Null
    Check 'Neustart: live' (WaitFor { (LogLines 'tray stream state=live viewers=0').Count -gt $before } 30)
    Get-CimInstance Win32_Process -Filter "Name = 'ffmpeg.exe' AND ParentProcessId = $($app.Id)" -Property ProcessId |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
    Check 'Ausfall: Log-Zeile failed' (WaitFor { (LogLines 'tray stream state=failed').Count -gt 0 } 10) ((LogLines 'tray stream state=failed') | Select-Object -First 1)
    Check 'Ausfall: Benachrichtigung' (WaitFor { (LogLines 'Sendung ausgefallen: ').Count -gt 0 } 5) ((LogLines 'Sendung ausgefallen: ') | Select-Object -First 1)
} finally {
    $exitSender = StartApp @('--dev-exit')
    $exitSender.WaitForExit(10000) | Out-Null
    if ($app -and -not $app.WaitForExit(10000)) { Stop-Process -Id $app.Id -Force }
    Get-Process ffmpeg -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $ffmpeg } | Stop-Process -Force
    Copy-Item (Join-Path $home_ 'logs/*.log') (Join-Path $artifacts 'verify-stream-tray.log') -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force $home_ -ErrorAction SilentlyContinue
}

@('| Prüfung | Ergebnis | Detail |', '|---|---|---|') + $rows | Set-Content -Path (Join-Path $artifacts 'verify-stream-tray.md') -Encoding UTF8
exit $(if ($script:failed -eq 0) { 0 } else { 1 })
