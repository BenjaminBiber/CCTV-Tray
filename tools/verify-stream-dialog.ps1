# Prüft den Dialog „Meine Kamera streamen…“ per UI Automation mit Testquelle (specs/002-eigener-stream: FR-101, FR-102, FR-107).
# Voraussetzung: powershell -File tools/fetch-ffmpeg.ps1 und dotnet build CctvTray.slnx -c Debug; keine CCTV-Tray-Instanz läuft.
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/verify-stream-dialog.ps1 [-Port 47124]
# Ablauf mit eigenem CCTVTRAY_HOME:
#   1. Port belegt: Start meldet „Port n ist belegt“ und bietet den nächsten freien Port an.
#   2. App mit --dev-stream-dialog --dev-stream-testsrc: Dialog öffnet, Mikrofon „Kein Ton“, Qualität 720p, Firewall-Hinweis.
#   3. „Senden starten“ → „Senden stoppen“, Link aus dem Feld lesen, HTTP 200 auf die Playlist, Screenshot nach artifacts/.
#   4. „Neuer Link“ + Rückfrage „Ja“: alter Link 404, neuer Link 200; Token in settings.json.
#   5. Fenster schließen (Escape): Sendung läuft weiter. Dialog erneut öffnen, „Senden stoppen“: Port frei.
# Ergebnis: PASS/FAIL je Prüfung, Exit-Code 0 bei Erfolg.
param([int]$Port = 47124)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe'
$ffmpeg = Join-Path (Split-Path -Parent $exe) 'Tools/ffmpeg/ffmpeg.exe'
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force $artifacts | Out-Null

if (-not (Test-Path $exe)) { throw "App fehlt: $exe (zuerst dotnet build)" }
if (-not (Test-Path $ffmpeg)) { throw "ffmpeg fehlt: $ffmpeg (zuerst tools/fetch-ffmpeg.ps1)" }
if (Get-Process CCTVTray -ErrorAction SilentlyContinue) { throw 'Es läuft bereits eine CCTV-Tray-Instanz.' }

$script:failed = 0
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "PASS  $name $detail" } else { Write-Host "FAIL  $name $detail"; $script:failed++ }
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

function TryFindWindow([int]$processId, [string]$id) {
    $cond = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $processId)),
        (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id)))
    $AE::RootElement.FindFirst($Scope::Children, $cond)
}

function FindWindow([int]$processId, [string]$id, [int]$seconds = 30) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        $el = TryFindWindow $processId $id
        if ($el) { return $el }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw "Fenster '$id' nicht gefunden"
}

function WaitGone([int]$processId, [string]$id, [int]$seconds = 5) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        if (-not (TryFindWindow $processId $id)) { return $true }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $deadline)
    return $false
}

function Visible($parent, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id)
    $el = $parent.FindFirst($Scope::Descendants, $cond)
    return ($null -ne $el -and -not $el.Current.IsOffscreen)
}

function Click($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Value($el) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value }
function Selected($el) {
    $sel = $el.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()
    if ($sel.Count -gt 0) { $sel[0].Current.Name } else { '' }
}

function WaitFor([scriptblock]$condition, [int]$seconds = 15) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    return $false
}

function Status([string]$url) {
    try { (Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 5).StatusCode }
    catch { if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { -1 } }
}

function PortFree([int]$p) {
    $l = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, $p)
    try { $l.Start(); $true } catch { $false } finally { $l.Stop() }
}

Add-Type -Namespace Shot -Name Native -MemberDefinition @'
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct RECT { public int Left, Top, Right, Bottom; }
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool GetWindowRect(System.IntPtr hwnd, out RECT rect);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool PrintWindow(System.IntPtr hwnd, System.IntPtr hdc, uint flags);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool PostMessage(System.IntPtr hWnd, uint msg, System.IntPtr wParam, System.IntPtr lParam);
'@

function Capture($window, [string]$path) {
    $hwnd = [IntPtr]$window.Current.NativeWindowHandle
    $r = New-Object Shot.Native+RECT
    [Shot.Native]::GetWindowRect($hwnd, [ref]$r) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($r.Right - $r.Left), ($r.Bottom - $r.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    [Shot.Native]::PrintWindow($hwnd, $hdc, 2) | Out-Null   # PW_RENDERFULLCONTENT
    $g.ReleaseHdc($hdc)
    $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

function PressEscape($window) {
    $hwnd = [System.IntPtr]$window.Current.NativeWindowHandle
    [Shot.Native]::PostMessage($hwnd, 0x0100, [System.IntPtr]0x1B, [System.IntPtr]0x00010001) | Out-Null
    Start-Sleep -Milliseconds 50
    [Shot.Native]::PostMessage($hwnd, 0x0101, [System.IntPtr]0x1B, [System.IntPtr]0xC0010001) | Out-Null
}

function NewHome([string]$name, [int]$port) {
    $dir = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-verify-streamdlg-$name-$PID"
    Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $dir | Out-Null
    @{ schemaVersion = 2; cameras = @(); stream = @{ quality = '720p'; port = $port } } |
        ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $dir 'settings.json') -Encoding UTF8
    return $dir
}

function StartApp([string]$cfg, [string[]]$flags) {
    $env:CCTVTRAY_HOME = $cfg
    $p = Start-Process -FilePath $exe -ArgumentList $flags -PassThru
    $env:CCTVTRAY_HOME = $null
    return $p
}

function StopApp($p, [string]$cfg) {
    $env:CCTVTRAY_HOME = $cfg
    Start-Process -FilePath $exe -ArgumentList '--dev-exit' -Wait | Out-Null
    $env:CCTVTRAY_HOME = $null
    if (-not $p.WaitForExit(10000)) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
}

# --- 1: Port belegt ---
$cfg = NewHome 'busy' $Port
$blocker = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, $Port)
$blocker.Start()
$app = StartApp $cfg @('--dev-stream-dialog', '--dev-stream-testsrc')
try {
    $win = FindWindow $app.Id 'StreamWindow'
    $toggle = Find $win 'ToggleButton'
    Check 'Port belegt: Start bedienbar' (WaitFor { $toggle.Current.IsEnabled }) ''
    Click $toggle
    $msg = Find $win 'MessageText'
    Check ('Port belegt: Meldung „Port ' + $Port + ' ist belegt“') (WaitFor { $msg.Current.Name -like "Port $Port ist belegt*" }) "($($msg.Current.Name))"
    Check 'Port belegt: Knopf „Freien Port verwenden“' ($null -ne (Find $win 'UseSuggestedPortButton' 5)) ''
}
finally {
    $blocker.Stop()
    StopApp $app $cfg
}

# --- 2–5: Senden, Link, Neuer Link, Schließen ---
$cfg = NewHome 'main' $Port
$app = StartApp $cfg @('--dev-stream-dialog', '--dev-stream-testsrc')
try {
    $win = FindWindow $app.Id 'StreamWindow'
    Check 'Dialog öffnet' $true
    $toggle = Find $win 'ToggleButton'
    Check 'Start bedienbar nach dem Laden' (WaitFor { $toggle.Current.IsEnabled }) ''
    Check 'Knopf „Senden starten“' ($toggle.Current.Name -eq 'Senden starten') "($($toggle.Current.Name))"
    Check 'Mikrofon „Kein Ton“' ((Selected (Find $win 'MicrophoneBox')) -eq 'Kein Ton') ''
    Check 'Qualität 720p' ((Selected (Find $win 'QualityBox')) -like '*720p*') "($(Selected (Find $win 'QualityBox')))"
    Check 'Firewall-Hinweis sichtbar' (Visible $win 'FirewallHint') ''

    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    Click $toggle
    Check 'Knopf „Senden stoppen“' (WaitFor { $toggle.Current.Name -eq 'Senden stoppen' } 15) "($($watch.ElapsedMilliseconds) ms)"
    $link = Value (Find $win 'LinkBox')
    Check 'Link im Feld' ($link -match "^http://[\d\.]+:$Port/live/[A-Za-z0-9_-]{22,}/index\.m3u8$") ''
    $local = $link -replace '^http://[\d\.]+:', 'http://127.0.0.1:'
    Check 'Link liefert HTTP 200' ((Status $local) -eq 200) ''
    if ($link -notmatch '^http://127\.') { Check 'Link über LAN-Adresse HTTP 200' ((Status $link) -eq 200) '' }

    Start-Sleep -Seconds 4   # Vorschau anlaufen lassen
    $shot = Join-Path $artifacts 'stream-dialog.png'
    Capture $win $shot
    Check 'Screenshot' (Test-Path $shot) $shot

    Click (Find $win 'RenewLinkButton')
    # Die Rückfrage ist ein Win32-MessageBox-Fenster mit Besitzer: UI Automation führt es unter dem Dialog oder unter dem Desktop.
    $script:yes = $null
    $isQuestion = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, [int]$app.Id)),
        (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, 'Neuer Link')),
        (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)))
    # Die Knöpfe erscheinen als Pane ohne InvokePattern; geklickt wird per BM_CLICK an das Fenster-Handle.
    $yesId = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, '6')   # IDYES
    WaitFor {
        $q = $win.FindFirst($Scope::Descendants, $isQuestion)
        if (-not $q) { $q = $AE::RootElement.FindFirst($Scope::Children, $isQuestion) }
        if ($q) { $script:yes = $q.FindFirst($Scope::Descendants, $yesId) }
        $null -ne $script:yes
    } 10 | Out-Null
    Check 'Rückfrage „Neuer Link“' ($null -ne $script:yes) ''
    [Shot.Native]::PostMessage([IntPtr]$script:yes.Current.NativeWindowHandle, 0x00F5, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    $box = Find $win 'LinkBox'
    Check 'Neuer Link im Feld' (WaitFor { (Value $box) -ne $link }) ''
    $newLocal = (Value $box) -replace '^http://[\d\.]+:', 'http://127.0.0.1:'
    Check 'Alter Link liefert 404' ((Status $local) -eq 404) ''
    Check 'Neuer Link liefert 200' ((Status $newLocal) -eq 200) ''
    $saved = (Get-Content (Join-Path $cfg 'settings.json') -Raw | ConvertFrom-Json).stream
    Check 'Neuer Token gespeichert' ($newLocal -like "*/live/$($saved.token)/*") ''
    Check 'Auswahl gespeichert (720p, kein Mikrofon)' ($saved.quality -eq '720p' -and -not $saved.audioDevice) ''

    PressEscape $win
    Check 'Escape schließt den Dialog' (WaitGone $app.Id 'StreamWindow') ''
    Start-Sleep -Seconds 1
    Check 'Sendung läuft nach dem Schließen weiter' ((Status $newLocal) -eq 200) ''
}
finally {
    StopApp $app $cfg
}
Check 'Port nach App-Ende frei' (PortFree $Port) ''

# Dialog erneut öffnen und stoppen
$app = StartApp $cfg @('--dev-stream-dialog', '--dev-stream-testsrc')
try {
    $win = FindWindow $app.Id 'StreamWindow'
    $toggle = Find $win 'ToggleButton'
    WaitFor { $toggle.Current.IsEnabled } | Out-Null
    Check 'Firewall-Hinweis nach erstem Senden ausgeblendet' (-not (Visible $win 'FirewallHint')) ''
    Click $toggle
    WaitFor { $toggle.Current.Name -eq 'Senden stoppen' } 15 | Out-Null
    Click $toggle
    Check 'Stopp: Knopf wieder „Senden starten“' (WaitFor { $toggle.Current.Name -eq 'Senden starten' } 10) ''
    Check 'Stopp: Port frei' (WaitFor { PortFree $Port } 5) ''
    Click (Find $win 'CloseButton')
    Check '„Schließen“ schließt den Dialog' (WaitGone $app.Id 'StreamWindow') ''
}
finally {
    StopApp $app $cfg
}

if ($script:failed -gt 0) { Write-Host "$($script:failed) Prüfung(en) fehlgeschlagen"; exit 1 }
Write-Host 'Alle Prüfungen bestanden'
