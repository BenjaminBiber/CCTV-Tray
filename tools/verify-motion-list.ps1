# Prüft das Fenster „Bewegungen…“ per UI Automation (specs/003 US4, FR-209).
# Testordner (CCTVTRAY_HOME) mit vorbereiteten Ereignissen: events.jsonl und JPEGs im Stil der Prüfclips
# (Farbverlauf 1280×720 mit Rechteck wie moving-box/small-box), dazu je Ereignis ein MP4-Clip (6 s aus den Prüfclips
# moving-box bzw. small-box) und eine Spur (.track.json) nach derselben Bahnformel wie in make-motion-clips.ps1.
# Geprüft: Anzahl, Reihenfolge (neueste zuerst), Dauer-Text, Clip-Spalte, Filter nach Kamera, keine Dateisperre durch
# Vorschaubilder; Vollbild-Ansicht (specs/003 FR-213): Öffnen per Enter, randlos auf dem ganzen Monitor, → wechselt das
# Ereignis, roter Rahmen im Bild, Entf + Bestätigen löscht Ereignis, Clip, Spur und Bilder, Esc schließt;
# „Alle löschen“ mit Rückfrage (Nein behält, Ja leert Liste, Index und Bilder), „Schließen“ und Escape.
# Screenshots: artifacts/motion-list.png, artifacts/motion-viewer.png.
# Voraussetzung: dotnet build CctvTray.slnx -c Debug, tools/fetch-ffmpeg.ps1; fehlen die Prüfclips, ruft das Skript
# tools/make-motion-clips.ps1 auf.
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/verify-motion-list.ps1
# Ergebnis: Ausgabe PASS/FAIL je Prüfung, Exit-Code 0 bei Erfolg.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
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

function PressKey($window, [int]$vk) {
    $hwnd = [System.IntPtr]$window.Current.NativeWindowHandle
    [Native.Win32]::PostMessage($hwnd, 0x0100, [System.IntPtr]$vk, [System.IntPtr]0x00010001) | Out-Null
    Start-Sleep -Milliseconds 50
    [Native.Win32]::PostMessage($hwnd, 0x0101, [System.IntPtr]$vk, [System.IntPtr]0xC0010001) | Out-Null
}

function PressEscape($window) { PressKey $window 0x1B }

# Bildschirmfoto des Fensterbereichs (das Vollbild liegt oben; PrintWindow erfasst das Video nicht immer).
function CaptureScreen($window, [string]$path) {
    $r = New-Object Native.Win32+RECT
    [Native.Win32]::GetWindowRect([IntPtr]$window.Current.NativeWindowHandle, [ref]$r) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($r.Right - $r.Left), ($r.Bottom - $r.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.Left, $r.Top, 0, 0, $bmp.Size)
    $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    # Rote Pixel des Rahmens zählen (Raster 4 px; die Prüfclips selbst enthalten kein Rot).
    $red = 0
    for ($y = 0; $y -lt $bmp.Height; $y += 4) {
        for ($x = 0; $x -lt $bmp.Width; $x += 4) {
            $c = $bmp.GetPixel($x, $y)
            if ($c.R -gt 200 -and $c.G -lt 60 -and $c.B -lt 60) { $red++ }
        }
    }
    $bmp.Dispose()
    return $red
}

# Spur nach der Bahnformel des Prüfclips (alle 200 ms ein Punkt, relativ zu 1280×720).
function NewTrack([string]$path, [double]$w, [double]$h, [double]$ax, [double]$fx, [double]$ay, [double]$fy, [double]$seconds) {
    $points = @()
    for ($ms = 0; $ms -le $seconds * 1000; $ms += 200) {
        $t = $ms / 1000.0
        $x = (100 + $ax * (1 + [math]::Sin($t * $fx))) / 1280
        $y = (200 + $ay * (1 + [math]::Cos($t * $fy))) / 720
        $points += [ordered]@{ offsetMs = $ms; x = $x; y = $y; width = $w / 1280; height = $h / 720 }
    }
    $json = [ordered]@{ version = 1; points = $points } | ConvertTo-Json -Depth 4 -Compress
    [System.IO.File]::WriteAllText($path, $json, (New-Object System.Text.UTF8Encoding($false)))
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
# Clips: je 6 s aus den Prüfclips, als MP4 ohne Ton (wie MotionClipWriter).
$ffmpeg = Join-Path $root 'src/CctvTray.App/Tools/ffmpeg/ffmpeg.exe'
$clipsRoot = Join-Path $artifacts 'motion-clips'
if (-not (Test-Path (Join-Path $clipsRoot 'small-box/index.m3u8'))) {
    & powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'make-motion-clips.ps1') | Out-Null
}
$mp4 = @{}
foreach ($name in 'moving-box', 'small-box') {
    $mp4[$name] = Join-Path $cfg "$name.mp4"
    & $ffmpeg -hide_banner -loglevel error -y -i (Join-Path $clipsRoot "$name/index.m3u8") -t 6 -an -c copy -movflags +faststart $mp4[$name]
}
$clipSpecs = @{
    'MOVING-BOX' = @{ src = 'moving-box'; w = 192; h = 144; ax = 400; fx = 1.3; ay = 150; fy = 0.9 }
    'SMALL-BOX'  = @{ src = 'small-box'; w = 96; h = 96; ax = 450; fx = 1.7; ay = 180; fy = 1.1 }
}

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
    $c = $clipSpecs[$s.name]
    $event.clipFile = "$day\$($s.name)_$stamp.mp4"
    $event.trackFile = "$day\$($s.name)_$stamp.track.json"
    $event.clipDurationMs = 6000
    Copy-Item $mp4[$c.src] (Join-Path $folder $event.clipFile)
    NewTrack (Join-Path $folder $event.trackFile) $c.w $c.h $c.ax $c.fx $c.ay $c.fy 6
    $lines += ($event | ConvertTo-Json -Compress)
}
[System.IO.File]::WriteAllText((Join-Path $folder 'events.jsonl'), (($lines -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding($false)))
$jpgCount = @(Get-ChildItem $folder -Recurse -Filter '*.jpg').Count
$mp4Count = @(Get-ChildItem $folder -Recurse -Filter '*.mp4').Count
Check 'Testordner vorbereitet' ($jpgCount -eq 10 -and $mp4Count -eq 5) "$jpgCount JPEGs, $mp4Count Clips"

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

    $clipText = (Rows $win)[0].FindFirst($Scope::Descendants, (ById 'EventClip')).Current.Name
    Check 'Clip-Spalte zeigt Länge' ($clipText -eq '0:06') "'$clipText'"

    # Vollbild-Ansicht: erste Zeile wählen, Enter.
    $first = (Rows $win)[0]
    $first.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $first.SetFocus()
    PressKey $win 0x0D
    $viewerCond = ById 'MotionViewerWindow'
    $viewer = FindWindow $app.Id $viewerCond 10
    Check 'Vollbild: Öffnen per Enter' $true
    $vr = New-Object Native.Win32+RECT
    [Native.Win32]::GetWindowRect([IntPtr]$viewer.Current.NativeWindowHandle, [ref]$vr) | Out-Null
    $screen = [System.Windows.Forms.Screen]::FromHandle([IntPtr]$win.Current.NativeWindowHandle).Bounds
    Check 'Vollbild: ganzer Monitor des Ereignisfensters' ($vr.Left -eq $screen.Left -and $vr.Top -eq $screen.Top -and ($vr.Right - $vr.Left) -eq $screen.Width -and ($vr.Bottom - $vr.Top) -eq $screen.Height) "Fenster=$($vr.Left),$($vr.Top),$($vr.Right),$($vr.Bottom) Monitor=$screen"
    $title1 = (Find $viewer 'ViewerTitle').Current.Name
    PressKey $viewer 0x27   # →
    Check 'Vollbild: → wechselt das Ereignis' (WaitFor { (Find $viewer 'ViewerTitle').Current.Name -ne $title1 }) "'$title1' → '$((Find $viewer 'ViewerTitle').Current.Name)'"
    Start-Sleep -Milliseconds 3500   # Clip läuft an; das erste Bild kann kurz hinter der Position liegen
    $red = CaptureScreen $viewer (Join-Path $artifacts 'motion-viewer.png')
    Check 'Screenshot artifacts/motion-viewer.png mit rotem Rahmen' ($red -gt 20) "$red rote Rasterpunkte"

    # Entf + Bestätigen: Ereignis 2 (SMALL-BOX) samt Clip, Spur und Bildern weg, Ansicht zeigt das nächste.
    $title2 = (Find $viewer 'ViewerTitle').Current.Name
    $before = @(Get-ChildItem $folder -Recurse -File | Where-Object Name -ne 'events.jsonl').Count
    PressKey $viewer 0x2E   # Entf
    Click (Find $viewer 'DeleteYes' 5)
    $after = 0
    $deleted = WaitFor { $script:after = @(Get-ChildItem $folder -Recurse -File | Where-Object Name -ne 'events.jsonl').Count; $script:after -eq $before - 4 }
    Check 'Vollbild: Entf löscht Bild, Vorschau, Clip und Spur' $deleted "vorher $before, nachher $after"
    Check 'Vollbild: Index ohne Ereignis' (WaitFor { @([System.IO.File]::ReadAllLines((Join-Path $folder 'events.jsonl')) | Where-Object { $_.Trim() }).Count -eq 4 })
    Check 'Vollbild: danach nächstes Ereignis' (WaitFor { (Find $viewer 'ViewerTitle').Current.Name -ne $title2 })
    Check 'Liste: 4 Ereignisse' (WaitFor { (Rows $win).Count -eq 4 })
    PressEscape $viewer
    Check 'Vollbild: Esc schließt' (WaitGone $app.Id $viewerCond)

    # Rückfrage mit Nein: nichts wird gelöscht.
    Click (Find $win 'DeleteAllButton')
    $box = FindWindow $app.Id (MessageBoxCond 'Alle löschen') 10
    ClickDialogButton $box '7'   # IDNO
    Check 'Alle löschen, Nein: Liste unverändert' (WaitFor { (Rows $win).Count -eq 4 })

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
