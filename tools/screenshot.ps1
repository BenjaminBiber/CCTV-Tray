# Erzeugt die README-Screenshots unter docs/screenshots/ aus der laufenden App.
# Voraussetzung: dotnet build CctvTray.slnx -c Debug (Debug wegen --dev-screenshot / --dev-settings / --dev-cameras)
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/screenshot.ps1
# Nur CC-lizenzierte Test-Streams (Blender Foundation, CC BY 3.0) und eine absichtlich offline URL -
# keine Bilder fremder Webcams.
# Flyout: die App nimmt die WebView2 selbst auf (--dev-screenshot, CapturePreviewAsync), weil PrintWindow
# die per DirectComposition gezeichnete WebView nur schwarz liefert. Dialoge: PrintWindow mit
# PW_RENDERFULLCONTENT, damit verdeckende Fenster nicht im Bild landen. Es werden keine Tasten an
# fremde Fenster geschickt.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type -Namespace Shot -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
'@

[Shot.Native]::SetProcessDPIAware() | Out-Null
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe'
$out = Join-Path $root 'docs/screenshots'
New-Item -ItemType Directory -Force $out | Out-Null

$bunny = 'https://test-streams.mux.dev/x36xhzz/x36xhzz.m3u8'
$tears = 'https://demo.unified-streaming.com/k8s/features/stable/video/tears-of-steel/tears-of-steel.ism/.m3u8'
$offline = 'https://hofkamera.weidezaun.net/hls/cam9/index.m3u8'

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]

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

function Find($parent, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id)
    $deadline = (Get-Date).AddSeconds(15)
    do {
        $el = $parent.FindFirst($Scope::Descendants, $cond)
        if ($el) { return $el }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw "Element '$id' nicht gefunden"
}

function Click($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
function SetText($el, [string]$text) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text) }

function Capture($window, [string]$name) {
    $hwnd = [IntPtr]$window.Current.NativeWindowHandle
    $r = New-Object Shot.Native+RECT
    [Shot.Native]::GetWindowRect($hwnd, [ref]$r) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($r.Right - $r.Left), ($r.Bottom - $r.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    [Shot.Native]::PrintWindow($hwnd, $hdc, 2) | Out-Null   # PW_RENDERFULLCONTENT
    $g.ReleaseHdc($hdc)
    $g.Dispose()
    $bmp.Save((Join-Path $out $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host "OK    $name"
}

function NewHome {
    $dir = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-screenshot-$PID"
    Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $dir | Out-Null
    # Doppelte Stream-URLs lehnt die App ab, daher bekommt die zweite Bunny-Kachel einen Query-Parameter.
    $cams = @(
        @{ id = [guid]::NewGuid().ToString(); name = 'LOBBY'; streamUrl = $bunny; enabled = $true },
        @{ id = [guid]::NewGuid().ToString(); name = 'PARKING'; streamUrl = $tears; enabled = $true },
        @{ id = [guid]::NewGuid().ToString(); name = 'ROOF'; streamUrl = "$($bunny)?cam=roof"; enabled = $true },
        @{ id = [guid]::NewGuid().ToString(); name = 'BACKDOOR'; streamUrl = $offline; enabled = $true })
    $json = @{ schemaVersion = 1; cameras = $cams } | ConvertTo-Json -Depth 5
    [System.IO.File]::WriteAllText((Join-Path $dir 'settings.json'), $json)
    return $dir
}

function StartApp([string]$cfg, [string[]]$arguments) {
    $env:CCTVTRAY_HOME = $cfg
    $p = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru
    $env:CCTVTRAY_HOME = $null
    return $p
}

function StopApp($p) {
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
    $p.WaitForExit()
}

$cfg = NewHome

# --- Flyout: Raster (grid, hero), Einzelansicht, NO SIGNAL; die App wartet bis zu 20 s auf tile.state live ---
$app = StartApp $cfg @('--dev-screenshot', "`"$out`"")
if (-not $app.WaitForExit(90000)) { StopApp $app; throw 'Flyout-Aufnahme nicht fertig geworden' }
foreach ($name in 'grid.png', 'hero.png', 'single.png', 'nosignal.png') {
    if (-not (Test-Path (Join-Path $out $name))) { throw "$name fehlt" }
    Write-Host "OK    $name"
}

# --- Einstellungen ---
$app = StartApp $cfg @('--dev-settings')
try {
    $win = FindWindow $app.Id 'SettingsWindow'
    Start-Sleep -Seconds 1
    Capture $win 'settings.png'
} finally { StopApp $app }

# --- Von Webseite erkennen (mit einer Test-Stream-URL) ---
$app = StartApp $cfg @('--dev-cameras')
try {
    $win = FindWindow $app.Id 'CamerasWindow'
    Click (Find $win 'DiscoverButton')
    $dlg = FindWindow $app.Id 'DiscoveryWindow'
    SetText (Find $dlg 'DiscoveryUrl') $tears
    Click (Find $dlg 'StartButton')
    Start-Sleep -Seconds 12
    Capture $dlg 'discovery.png'
} finally { StopApp $app }

# --- Tray-Menü: die App rendert das Menü selbst (--dev-traymenu), übernommen wird die 100-%-Aufnahme ---
$menuDir = Join-Path $cfg 'traymenu'
$app = StartApp $cfg @('--dev-traymenu', "`"$menuDir`"")
if (-not $app.WaitForExit(30000)) { StopApp $app; throw 'Tray-Menü-Aufnahme nicht fertig geworden' }
Copy-Item (Join-Path $menuDir 'traymenu-100.png') (Join-Path $out 'traymenu.png')
Write-Host "OK    traymenu.png"

# --- Meine Kamera streamen: synthetische Testquelle von ffmpeg (--dev-stream-testsrc), keine echte Webcam ---
$ffmpeg = Join-Path (Split-Path -Parent $exe) 'Tools/ffmpeg/ffmpeg.exe'
if (-not (Test-Path $ffmpeg)) { throw "ffmpeg fehlt: $ffmpeg (zuerst tools/fetch-ffmpeg.ps1)" }
$app = StartApp $cfg @('--dev-stream-dialog', '--dev-stream-testsrc')
try {
    $win = FindWindow $app.Id 'StreamWindow'
    $toggle = Find $win 'ToggleButton'
    $deadline = (Get-Date).AddSeconds(15)
    while (-not $toggle.Current.IsEnabled -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
    Click $toggle
    $deadline = (Get-Date).AddSeconds(15)
    while ($toggle.Current.Name -ne 'Senden stoppen' -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
    Start-Sleep -Seconds 5   # Vorschau anlaufen lassen
    Capture $win 'stream.png'
    Click $toggle
    Start-Sleep -Seconds 2
} finally { StopApp $app }

Remove-Item -Recurse -Force $cfg -ErrorAction SilentlyContinue

# --- Bewegungserkennung: Aufnahmen der Prüfskripte mit den synthetischen Prüfclips (tools/make-motion-clips.ps1) ---
# verify-motion-zones.ps1 nimmt den Zonen-Editor auf (Clip zone-only), verify-motion-list.ps1 das Fenster „Bewegungen“.
foreach ($pair in @(@('verify-motion-zones.ps1', 'zone-editor.png', 'motion-zones.png'), @('verify-motion-list.ps1', 'motion-list.png', 'motion-list.png'))) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $pair[0]) | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "$($pair[0]) fehlgeschlagen" }
    Copy-Item (Join-Path $root "artifacts/$($pair[1])") (Join-Path $out $pair[2])
    Write-Host "OK    $($pair[2])"
}
Write-Host "Fertig: $out"
