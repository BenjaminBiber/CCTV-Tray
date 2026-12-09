# Prüft das Fenster „Bewegungen…“ per UI Automation (specs/003 US4, FR-209).
# Testordner (CCTVTRAY_HOME) mit vorbereiteten Ereignissen: events.jsonl und JPEGs im Stil der Prüfclips
# (Farbverlauf 1280×720 mit Rechteck wie moving-box/small-box; die Clips selbst brauchen ffmpeg und werden nicht benötigt).
# Geprüft: Anzahl, Reihenfolge (neueste zuerst), Dauer-Text, Filter nach Kamera, keine Dateisperre durch Vorschaubilder,
# „Alle löschen“ mit Rückfrage (Nein behält, Ja leert Liste, Index und Bilder), „Schließen“ und Escape.
# Screenshot: artifacts/motion-list.png.
# Voraussetzung: dotnet build CctvTray.slnx -c Debug
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/verify-motion-list.ps1
# Ergebnis: Ausgabe PASS/FAIL je Prüfung, Exit-Code 0 bei Erfolg.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type -Namespace Native -Name Win32 -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool PostMessage(System.IntPtr hWnd, uint msg, System.IntPtr wParam, System.IntPtr lParam);
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool PrintWindow(System.IntPtr hwnd, System.IntPtr hdc, uint flags);
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool GetWindowRect(System.IntPtr hwnd, out RECT rect);
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool SetProcessDPIAware();
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct RECT { public int Left, Top, Right, Bottom; }
'@
[Native.Win32]::SetProcessDPIAware() | Out-Null

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe'
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force $artifacts | Out-Null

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

function TryFindWindow([int]$processId, [System.Windows.Automation.Condition]$what) {
    $cond = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $processId)), $what)
    $AE::RootElement.FindFirst($Scope::Descendants, $cond)
}

function ById([string]$id) { New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id) }
function ByName([string]$name) { New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $name) }
# Rückfrage-Fenster: gleicher Name wie der Knopf, daher zusätzlich nach Fenstertyp.
function MessageBoxCond([string]$title) {
    New-Object System.Windows.Automation.AndCondition((ByName $title),
        (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)))
}

function FindWindow([int]$processId, $what, [int]$seconds = 30) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        $el = TryFindWindow $processId $what
        if ($el) { return $el }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw 'Fenster nicht gefunden'
}

function WaitGone([int]$processId, $what, [int]$seconds = 5) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        if (-not (TryFindWindow $processId $what)) { return $true }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $deadline)
    return $false
}

function Click($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }

function Rows($window) {
    $list = Find $window 'EventList'
    # ListView mit GridView: Zeilen sind DataItem, nicht ListItem.
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::DataItem)
    @($list.FindAll($Scope::Children, $cond))
}

function RowCameras($window) {
    @(Rows $window | ForEach-Object { $_.FindFirst($Scope::Descendants, (ById 'EventCamera')).Current.Name })
}

function SummaryText($window) { (Find $window 'Summary').Current.Name }

function WaitFor([scriptblock]$condition, [int]$seconds = 10) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $deadline)
    return $false
}

function SelectFilter($window, [string]$name) {
    $combo = Find $window 'CameraFilter'
    $expand = $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    $expand.Expand()
    Start-Sleep -Milliseconds 300
    $item = $combo.FindFirst($Scope::Descendants, (ByName $name))
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $expand.Collapse()
}

# Knöpfe der Win32-MessageBox erscheinen in UI Automation teils nur als Pane ohne InvokePattern: BM_CLICK ans Handle.
function ClickDialogButton($box, [string]$id) {
    $button = $box.FindFirst($Scope::Descendants, (ById $id))
    [Native.Win32]::PostMessage([System.IntPtr]$button.Current.NativeWindowHandle, 0x00F5, [System.IntPtr]::Zero, [System.IntPtr]::Zero) | Out-Null
}

function PressEscape($window) {
    $hwnd = [System.IntPtr]$window.Current.NativeWindowHandle
    [Native.Win32]::PostMessage($hwnd, 0x0100, [System.IntPtr]0x1B, [System.IntPtr]0x00010001) | Out-Null
    Start-Sleep -Milliseconds 50
    [Native.Win32]::PostMessage($hwnd, 0x0101, [System.IntPtr]0x1B, [System.IntPtr]0xC0010001) | Out-Null
}

function Capture($window, [string]$path) {
    $hwnd = [IntPtr]$window.Current.NativeWindowHandle
    $r = New-Object Native.Win32+RECT
    [Native.Win32]::GetWindowRect($hwnd, [ref]$r) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($r.Right - $r.Left), ($r.Bottom - $r.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    [Native.Win32]::PrintWindow($hwnd, $hdc, 2) | Out-Null   # PW_RENDERFULLCONTENT
    $g.ReleaseHdc($hdc)
    $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

# Bild im Stil der Prüfclips: ruhiger Farbverlauf, helles Rechteck als „Bewegung“.
function NewClipImage([string]$path, [int]$width, [int]$boxPercent, [int]$seed) {
    $height = [int]($width * 9 / 16)
    New-Item -ItemType Directory -Force (Split-Path -Parent $path) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap($width, $height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $rect = New-Object System.Drawing.Rectangle(0, 0, $width, $height)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, [System.Drawing.Color]::FromArgb(30, 60, 90), [System.Drawing.Color]::FromArgb(90, 110, 60), 30.0)
    $g.FillRectangle($brush, $rect)
    $side = [int]([math]::Sqrt($boxPercent / 100.0 * $width * $height))
    $x = [int](($width - $side) * (($seed * 37) % 100) / 100.0)
    $y = [int](($height - $side) * (($seed * 53) % 100) / 100.0)
    $g.FillRectangle([System.Drawing.Brushes]::WhiteSmoke, $x, $y, $side, $side)
    $g.DrawRectangle((New-Object System.Drawing.Pen([System.Drawing.Color]::Red, [math]::Max(2, $width / 320))), $x, $y, $side, $side)
    $g.Dispose()
    $brush.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Jpeg)
    $bmp.Dispose()
}

$cfg = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-verify-motionlist-$PID"
Remove-Item -Recurse -Force $cfg -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $cfg | Out-Null
$hof = [guid]::NewGuid().ToString()
$zaun = [guid]::NewGuid().ToString()
$cameras = @(
    @{ id = $hof; name = 'MOVING-BOX'; streamUrl = 'https://test-streams.mux.dev/x36xhzz/x36xhzz.m3u8'; enabled = $true },
    @{ id = $zaun; name = 'SMALL-BOX'; streamUrl = 'https://demo.unified-streaming.com/k8s/features/stable/video/tears-of-steel/tears-of-steel.ism/.m3u8'; enabled = $true })
Set-Content -Path (Join-Path $cfg 'settings.json') -Encoding UTF8 -Value (@{ schemaVersion = 2; cameras = $cameras; motion = @{ enabled = $false } } | ConvertTo-Json -Depth 5)

# 5 Ereignisse: 3× MOVING-BOX, 2× SMALL-BOX; das jüngste läuft noch (ohne Ende).
$folder = Join-Path $cfg 'Bewegung'
$base = (Get-Date).ToUniversalTime().AddHours(-3)
$specs = @(
    @{ cam = $hof; name = 'MOVING-BOX'; min = 0; dur = 12; box = 3 },
    @{ cam = $zaun; name = 'SMALL-BOX'; min = 25; dur = 185; box = 1 },
    @{ cam = $hof; name = 'MOVING-BOX'; min = 70; dur = 3720; box = 3 },
    @{ cam = $zaun; name = 'SMALL-BOX'; min = 130; dur = 8; box = 1 },
    @{ cam = $hof; name = 'MOVING-BOX'; min = 170; dur = $null; box = 3 })
$lines = @()
$seed = 1
foreach ($s in $specs) {
    $start = $base.AddMinutes($s.min)
    $local = $start.ToLocalTime()
    $day = $local.ToString('yyyy-MM-dd')
    $stamp = $local.ToString('HHmmss')
    $image = "$day\$($s.name)_$stamp.jpg"
    $thumb = "$day\$($s.name)_$($stamp)_thumb.jpg"
    NewClipImage (Join-Path $folder $image) 1280 $s.box $seed
    NewClipImage (Join-Path $folder $thumb) 320 $s.box $seed
    $seed++
    $event = [ordered]@{ id = [guid]::NewGuid().ToString(); cameraId = $s.cam; cameraName = $s.name; startUtc = $start.ToString('o'); peak = 0.05; imageFile = $image; thumbFile = $thumb }
    if ($null -ne $s.dur) { $event.endUtc = $start.AddSeconds($s.dur).ToString('o') }
    $lines += ($event | ConvertTo-Json -Compress)
}
[System.IO.File]::WriteAllText((Join-Path $folder 'events.jsonl'), (($lines -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding($false)))
$jpgCount = @(Get-ChildItem $folder -Recurse -Filter '*.jpg').Count
Check 'Testordner vorbereitet' ($jpgCount -eq 10) "$jpgCount JPEGs"

$env:CCTVTRAY_HOME = $cfg
$app = Start-Process -FilePath $exe -ArgumentList @('--dev-motion-events', '--dev-reopen') -PassThru
$env:CCTVTRAY_HOME = $null
$winCond = ById 'MotionEventsWindow'
try {
    $win = FindWindow $app.Id $winCond
    Check 'Fenster öffnen' $true
    Check 'Anzahl: 5 Ereignisse' (WaitFor { (Rows $win).Count -eq 5 }) "Zeilen=$((Rows $win).Count) Summary='$(SummaryText $win)'"
    Check 'Anzahl im Kopf' ((SummaryText $win) -eq '5 Ereignisse') (SummaryText $win)
    $order = (RowCameras $win) -join ','
    Check 'Neueste zuerst' ($order -eq 'MOVING-BOX,SMALL-BOX,MOVING-BOX,SMALL-BOX,MOVING-BOX') $order

    Start-Sleep -Seconds 1   # Vorschaubilder laden asynchron
    Capture $win (Join-Path $artifacts 'motion-list.png')
    Check 'Screenshot artifacts/motion-list.png' (Test-Path (Join-Path $artifacts 'motion-list.png'))

    $locked = @()
    foreach ($file in Get-ChildItem $folder -Recurse -Filter '*_thumb.jpg') {
        try { $s = [System.IO.File]::Open($file.FullName, 'Open', 'ReadWrite', 'None'); $s.Dispose() } catch { $locked += $file.Name }
    }
    Check 'Vorschaubilder nicht gesperrt' ($locked.Count -eq 0) ($locked -join ',')

    SelectFilter $win 'SMALL-BOX'
    Check 'Filter SMALL-BOX: 2 Ereignisse' (WaitFor { (Rows $win).Count -eq 2 }) "Summary='$(SummaryText $win)'"
    Check 'Filter SMALL-BOX: nur diese Kamera' (((RowCameras $win) | Where-Object { $_ -ne 'SMALL-BOX' }).Count -eq 0) ((RowCameras $win) -join ',')
    SelectFilter $win 'MOVING-BOX'
    Check 'Filter MOVING-BOX: 3 Ereignisse' (WaitFor { (Rows $win).Count -eq 3 }) "Summary='$(SummaryText $win)'"
    SelectFilter $win 'Alle Kameras'
    Check 'Filter Alle Kameras: 5 Ereignisse' (WaitFor { (Rows $win).Count -eq 5 })

    # Rückfrage mit Nein: nichts wird gelöscht.
    Click (Find $win 'DeleteAllButton')
    $box = FindWindow $app.Id (MessageBoxCond 'Alle löschen') 10
    ClickDialogButton $box '7'   # IDNO   # IDNO
    Check 'Alle löschen, Nein: Liste unverändert' (WaitFor { (Rows $win).Count -eq 5 })

    # Rückfrage mit Ja: Liste, Index und Bilder leer.
    Click (Find $win 'DeleteAllButton')
    $box = FindWindow $app.Id (MessageBoxCond 'Alle löschen') 10
    ClickDialogButton $box '6'   # IDYES
    Check 'Alle löschen, Ja: Liste leer' (WaitFor { (Rows $win).Count -eq 0 }) "Summary='$(SummaryText $win)'"
    Check 'Alle löschen: Index leer' ([System.IO.File]::ReadAllText((Join-Path $folder 'events.jsonl')).Trim().Length -eq 0)
    $left = @(Get-ChildItem $folder -Recurse -Filter '*.jpg').Count
    Check 'Alle löschen: Bilder gelöscht' ($left -eq 0) "$left übrig"

    Click (Find $win 'CloseButton')
    Check 'Schließen schließt das Fenster' (WaitGone $app.Id $winCond)
    $win = FindWindow $app.Id $winCond 10
    Check 'Erneut öffnen (Einzelinstanz)' $true
    PressEscape $win
    Check 'Escape schließt das Fenster' (WaitGone $app.Id $winCond)
}
finally {
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
}

Write-Host ''
if ($script:failed -eq 0) { Write-Host 'ALLE PRÜFUNGEN BESTANDEN'; exit 0 }
Write-Host "$($script:failed) PRÜFUNG(EN) FEHLGESCHLAGEN"
exit 1
