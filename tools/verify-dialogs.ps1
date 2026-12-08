# Prüft „Abbrechen“/„Schließen“/Escape in allen Dialogen per UI Automation (Ticket CCTV-0026).
# Nicht-modal geöffnet: Einstellungen, Kameras verwalten, Über. Modal: Kamera bearbeiten, Von Webseite erkennen.
# Voraussetzung: dotnet build CctvTray.slnx -c Debug
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/verify-dialogs.ps1
# Ergebnis: Ausgabe PASS/FAIL je Prüfung, Exit-Code 0 bei Erfolg. Eigener CCTVTRAY_HOME-Testordner je Szenario.
# Das Debug-Argument --dev-reopen öffnet jeden Dialog nach dem ersten Schließen einmal erneut (Prüfung „erneut öffnen“).

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe'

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
    $AE::RootElement.FindFirst($Scope::Descendants, $cond)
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

function Click($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
function SetText($el, [string]$text) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text) }
function Value($el) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value }

Add-Type -Namespace Native -Name Win32 -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool PostMessage(System.IntPtr hWnd, uint msg, System.IntPtr wParam, System.IntPtr lParam);
'@

# SendKeys scheitert in nicht interaktiven Sitzungen (Zugriff verweigert); WM_KEYDOWN/WM_KEYUP gehen direkt an das Fenster.
function PressEscape($window) {
    $hwnd = [System.IntPtr]$window.Current.NativeWindowHandle
    [Native.Win32]::PostMessage($hwnd, 0x0100, [System.IntPtr]0x1B, [System.IntPtr]0x00010001) | Out-Null
    Start-Sleep -Milliseconds 50
    [Native.Win32]::PostMessage($hwnd, 0x0101, [System.IntPtr]0x1B, [System.IntPtr]0xC0010001) | Out-Null
}

function Sha([string]$path) { (Get-FileHash -Algorithm SHA256 -Path $path).Hash }

function Channels($window) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'Channel')
    @($window.FindAll($Scope::Descendants, $cond) | ForEach-Object { $_.Current.Name })
}

function NewHome([string]$name) {
    $dir = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-verify-$name-$PID"
    Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $dir | Out-Null
    $camera = @{ id = [guid]::NewGuid().ToString(); name = 'BUNNY'; streamUrl = 'https://test-streams.mux.dev/x36xhzz/x36xhzz.m3u8'; enabled = $true }
    Set-Content -Path (Join-Path $dir 'settings.json') -Value (@{ schemaVersion = 1; cameras = @($camera) } | ConvertTo-Json -Depth 5) -Encoding UTF8
    return $dir
}

function StartApp([string]$cfg, [string[]]$flags) {
    $env:CCTVTRAY_HOME = $cfg
    $p = Start-Process -FilePath $exe -ArgumentList $flags -PassThru
    $env:CCTVTRAY_HOME = $null
    return $p
}

function ReadLog([string]$cfg) {
    Get-ChildItem (Join-Path $cfg 'logs') -Filter '*.log' | ForEach-Object {
        $s = [System.IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
        try { (New-Object System.IO.StreamReader($s)).ReadToEnd() } finally { $s.Dispose() }
    }
}

function CountMatches([string]$text, [string]$pattern) { ([regex]::Matches($text, $pattern)).Count }

# --- 1: Einstellungen (nicht modal): Abbrechen verwirft, erneut öffnen, Escape ---
$cfg = NewHome 'settings'
$file = Join-Path $cfg 'settings.json'
$app = StartApp $cfg @('--dev-settings', '--dev-reopen')
try {
    $win = FindWindow $app.Id 'SettingsWindow'
    Check 'Einstellungen öffnen' $true
    $before = Sha $file
    SetText (Find $win 'GraceSeconds') '99'
    Check 'Wert im Feld geändert' ((Value (Find $win 'GraceSeconds')) -eq '99')
    Click (Find $win 'CancelButton')
    Check 'Einstellungen: Abbrechen schließt das Fenster' (WaitGone $app.Id 'SettingsWindow')
    Check 'Einstellungen: settings.json unverändert (SHA-256)' ((Sha $file) -eq $before) "$before"
    $win = FindWindow $app.Id 'SettingsWindow' 10
    Check 'Einstellungen: erneut öffnen' $true
    Check 'Einstellungen: geänderter Wert nicht übernommen' ((Value (Find $win 'GraceSeconds')) -ne '99') (Value (Find $win 'GraceSeconds'))
    PressEscape $win
    Check 'Einstellungen: Escape schließt das Fenster' (WaitGone $app.Id 'SettingsWindow')
    Check 'Einstellungen: settings.json nach Escape unverändert' ((Sha $file) -eq $before)
}
finally {
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
}

# --- 2: Über (nicht modal) ---
$cfg = NewHome 'about'
$app = StartApp $cfg @('--dev-about', '--dev-reopen')
try {
    $win = FindWindow $app.Id 'AboutWindow'
    Check 'Über öffnen' $true
    Click (Find $win 'CloseButton')
    Check 'Über: Schließen schließt das Fenster' (WaitGone $app.Id 'AboutWindow')
    $win = FindWindow $app.Id 'AboutWindow' 10
    Check 'Über: erneut öffnen' $true
    PressEscape $win
    Check 'Über: Escape schließt das Fenster' (WaitGone $app.Id 'AboutWindow')
}
finally {
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
}

# --- 3: Kameras verwalten (nicht modal) mit den modalen Unterdialogen ---
$cfg = NewHome 'cameras'
$file = Join-Path $cfg 'settings.json'
$app = StartApp $cfg @('--dev-cameras', '--dev-reopen')
try {
    $win = FindWindow $app.Id 'CamerasWindow'
    Check 'Kameras öffnen' $true
    $before = Sha $file
    $channels = (Channels $win) -join ','

    # Modal: Kamera bearbeiten → Abbrechen liefert DialogResult=false, nichts wird übernommen.
    Click (Find $win 'AddButton')
    $edit = FindWindow $app.Id 'CameraEditWindow'
    SetText (Find $edit 'CameraName') 'VERWORFEN'
    Click (Find $edit 'CancelButton')
    Check 'Kamera bearbeiten: Abbrechen schließt das Fenster' (WaitGone $app.Id 'CameraEditWindow')
    Check 'Kamera bearbeiten: Kamera nicht hinzugefügt (DialogResult=false)' (((Channels $win) -join ',') -eq $channels) ((Channels $win) -join ',')
    Check 'Kameras: Fenster bleibt nach Unterdialog offen' ($null -ne (TryFindWindow $app.Id 'CamerasWindow'))

    # Modal: Erkennung → Schließen.
    Click (Find $win 'DiscoverButton')
    $disc = FindWindow $app.Id 'DiscoveryWindow'
    Click (Find $disc 'CloseButton')
    Check 'Erkennung: Schließen schließt das Fenster' (WaitGone $app.Id 'DiscoveryWindow')
    Check 'Kameras: Fenster bleibt nach Erkennung offen' ($null -ne (TryFindWindow $app.Id 'CamerasWindow'))

    # Nicht modal: Abbrechen verwirft, erneut öffnen, Escape.
    Click (Find $win 'CancelButton')
    Check 'Kameras: Abbrechen schließt das Fenster' (WaitGone $app.Id 'CamerasWindow')
    Check 'Kameras: settings.json unverändert (SHA-256)' ((Sha $file) -eq $before) "$before"
    $win = FindWindow $app.Id 'CamerasWindow' 10
    Check 'Kameras: erneut öffnen' $true
    PressEscape $win
    Check 'Kameras: Escape schließt das Fenster' (WaitGone $app.Id 'CamerasWindow')
    Check 'Kameras: settings.json nach Escape unverändert' ((Sha $file) -eq $before)
}
finally {
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
}

Write-Host ''
if ($script:failed -eq 0) { Write-Host 'ALLE PRÜFUNGEN BESTANDEN'; exit 0 }
Write-Host "$($script:failed) PRÜFUNG(EN) FEHLGESCHLAGEN"
exit 1
