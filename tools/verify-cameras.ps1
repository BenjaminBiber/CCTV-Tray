# Prüft den Dialog „Kameras verwalten“ per UI Automation (quickstart.md, US3 Szenarien 1, 5, 6).
# Voraussetzung: dotnet build CctvTray.slnx -c Debug
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/verify-cameras.ps1
# Ergebnis: Ausgabe PASS/FAIL je Prüfung, Screenshot artifacts/cameras.png, Exit-Code 0 bei Erfolg.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe'
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force $artifacts | Out-Null

$bbb = 'https://test-streams.mux.dev/x36xhzz/x36xhzz.m3u8'
$tears = 'https://demo.unified-streaming.com/k8s/features/stable/video/tears-of-steel/tears-of-steel.ism/.m3u8'
$offline = 'https://hofkamera.weidezaun.net/hls/cam9/index.m3u8'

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
function SetText($el, [string]$text) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text) }
function Text($el) { $el.Current.Name }

function WaitText($el, [string]$pattern, [int]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        $t = Text $el
        if ($t -match $pattern) { return $t }
        Start-Sleep -Milliseconds 500
    } while ((Get-Date) -lt $deadline)
    return Text $el
}

function Channels($window) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'Channel')
    @($window.FindAll($Scope::Descendants, $cond) | ForEach-Object { $_.Current.Name })
}

function SelectRow($window, [int]$index) {
    $list = Find $window 'CameraList'
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::DataItem)
    $items = $list.FindAll($Scope::Children, $cond)
    $items[$index].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
}

function Screenshot($el, [string]$path) {
    $r = $el.Current.BoundingRectangle
    $bmp = New-Object System.Drawing.Bitmap([int]$r.Width, [int]$r.Height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen([int]$r.X, [int]$r.Y, 0, 0, $bmp.Size)
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
}

function NewHome([string]$name, [string]$json) {
    $dir = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-verify-$name-$PID"
    Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $dir | Out-Null
    if ($json) { Set-Content -Path (Join-Path $dir 'settings.json') -Value $json -Encoding UTF8 }
    return $dir
}

function Camera([string]$name, [string]$url) {
    @{ id = [guid]::NewGuid().ToString(); name = $name; streamUrl = $url; enabled = $true }
}

function StartApp([string]$cfg, [string[]]$extra) {
    $env:CCTVTRAY_HOME = $cfg
    $p = Start-Process -FilePath $exe -ArgumentList (@('--dev-cameras') + $extra) -PassThru
    $env:CCTVTRAY_HOME = $null
    return $p
}

function ReadLog([string]$cfg) {
    Get-ChildItem (Join-Path $cfg 'logs') -Filter '*.log' | ForEach-Object {
        $s = [System.IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
        try { (New-Object System.IO.StreamReader($s)).ReadToEnd() } finally { $s.Dispose() }
    }
}

# --- 1: Hinzufügen mit Vorschau (live/nosignal), Auf/Ab, Speichern → Raster ---
$json = @{ schemaVersion = 1; cameras = @(Camera 'BUNNY' $bbb) } | ConvertTo-Json -Depth 5
$cfg1 = NewHome 'main' $json
$app = StartApp $cfg1 @('--show')
try {
    $win = FindWindow $app.Id 'CamerasWindow'
    Check 'Dialog öffnet' $true
    Check 'Ausgangslage CH 1' (((Channels $win) -join ',') -eq 'CH 1') ((Channels $win) -join ',')

    # Nicht erreichbare URL: Vorschau meldet kein Signal, Speichern geht trotzdem.
    Click (Find $win 'AddButton')
    $edit = FindWindow $app.Id 'CameraEditWindow'
    SetText (Find $edit 'CameraName') 'OFFLINE'
    SetText (Find $edit 'CameraUrl') $offline
    Click (Find $edit 'PreviewButton')
    $status = WaitText (Find $edit 'PreviewStatus') 'Kein Signal' 40
    Check 'Vorschau offline → Kein Signal' ($status -match 'Kein Signal') $status
    Click (Find $edit 'SaveButton')
    Start-Sleep -Milliseconds 800
    Check 'Speichern trotz fehlgeschlagener Vorschau' (((Channels $win) -join ',') -eq 'CH 1,CH 2') ((Channels $win) -join ',')

    # Erreichbare URL: Vorschau wird live.
    Click (Find $win 'AddButton')
    $edit = FindWindow $app.Id 'CameraEditWindow'
    SetText (Find $edit 'CameraName') 'TEARS'
    SetText (Find $edit 'CameraUrl') $tears
    Click (Find $edit 'PreviewButton')
    $status = WaitText (Find $edit 'PreviewStatus') '^Live$' 40
    Check 'Vorschau erreichbar → Live' ($status -eq 'Live') $status
    Start-Sleep -Seconds 2
    Screenshot $edit (Join-Path $artifacts 'cameras-edit.png')
    Click (Find $edit 'SaveButton')
    Start-Sleep -Milliseconds 800
    Check 'Neue Kamera als nächster Kanal' (((Channels $win) -join ',') -eq 'CH 1,CH 2,CH 3') ((Channels $win) -join ',')

    # Auf/Ab ändert die Kanalnummern: OFFLINE (Zeile 2) ab → Reihenfolge BUNNY, TEARS, OFFLINE.
    SelectRow $win 1
    Click (Find $win 'MoveDownButton')
    Start-Sleep -Milliseconds 500
    SelectRow $win 1
    Click (Find $win 'MoveUpButton')
    Start-Sleep -Milliseconds 500
    $names = @($win.FindAll($Scope::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::DataItem))) | ForEach-Object {
        ($_.FindAll($Scope::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join ' '
    })
    Check 'Auf/Ab sortiert' ($names[0] -match 'TEARS' -and $names[1] -match 'BUNNY') ($names -join ' | ')
    Screenshot $win (Join-Path $artifacts 'cameras.png')

    Click (Find $win 'SaveButton')
    Start-Sleep -Seconds 20
    $log = ReadLog $cfg1
    Check 'Log config mit 3 Kameras' ($log -match 'Konfiguration geändert: 3 Kameras im Raster')
    Check 'Log tile.state TEARS als CH 1 live' ($log -match 'tile.state channel=1 camera=TEARS state=live')
    Check 'Log preview tile.state live' ($log -match 'preview tile.state .* state=live')
    Check 'Log preview tile.state nosignal' ($log -match 'preview tile.state .* state=nosignal')
    $saved = Get-Content (Join-Path $cfg1 'settings.json') -Raw | ConvertFrom-Json
    Check 'settings.json Reihenfolge' ((($saved.cameras | ForEach-Object name) -join ',') -eq 'TEARS,BUNNY,OFFLINE') (($saved.cameras | ForEach-Object name) -join ',')
}
finally {
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
}

# --- 2: Hinweis bei mehr als 9 aktivierten Kameras ---
$many = 1..10 | ForEach-Object { Camera "CAM$_" "https://example.invalid/cam$_/index.m3u8" }
$cfg2 = NewHome 'many' (@{ schemaVersion = 1; cameras = $many } | ConvertTo-Json -Depth 5)
$app = StartApp $cfg2 @()
try {
    $win = FindWindow $app.Id 'CamerasWindow'
    $hint = Text (Find $win 'GridHint')
    Check 'Hinweis > 9 Kameras' ($hint -match 'Mehr als 9') $hint
    $toggles = $win.FindAll($Scope::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'EnabledToggle')))
    $toggles[9].GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    Start-Sleep -Milliseconds 500
    Check 'Hinweis weg nach Deaktivieren' ((Text (Find $win 'GridHint')) -eq '')
}
finally {
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
}

# --- 3: Ungültige settings.json sperrt den Dialog ---
$cfg3 = NewHome 'invalid' '{ "schemaVersion": 1, "cameras": [ { "name": "" '
$app = StartApp $cfg3 @()
try {
    $win = FindWindow $app.Id 'CamerasWindow'
    $lock = Text (Find $win 'LockMessage')
    Check 'Sperrhinweis sichtbar' ($lock -match 'ungültig') $lock
    Check 'Hinzufügen gesperrt' (-not (Find $win 'AddButton').Current.IsEnabled)
    Check 'Speichern gesperrt' (-not (Find $win 'SaveButton').Current.IsEnabled)
}
finally {
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
}

Write-Host ''
if ($script:failed -eq 0) { Write-Host 'ALLE PRÜFUNGEN BESTANDEN'; exit 0 }
Write-Host "$($script:failed) PRÜFUNG(EN) FEHLGESCHLAGEN"
exit 1
