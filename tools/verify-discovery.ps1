# Prüft den Dialog „Von Webseite erkennen“ per UI Automation (quickstart.md V11, V12; US3 Szenarien 2–4).
# Voraussetzung: dotnet build CctvTray.slnx -c Debug
# Aufruf: powershell -ExecutionPolicy Bypass -File tools/verify-discovery.ps1
# Ergebnis: Ausgabe PASS/FAIL je Prüfung, Exit-Code 0 bei Erfolg.
# Bewusst ohne Screenshots: die Referenzseite zeigt fremde Webcams, und CopyFromScreen erfasst verdeckende Fenster.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src/CctvTray.App/bin/Debug/net10.0-windows/CCTVTray.exe'

$page = 'https://hofkamera.weidezaun.net'
$cam1 = 'https://hofkamera.weidezaun.net/hls/cam1/index.m3u8'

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

function FindAllById($parent, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id)
    @($parent.FindAll($Scope::Descendants, $cond))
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
function Value($el) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value }
function IsOn($el) { $el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On' }

function WaitText($el, [string]$pattern, [int]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        $t = Text $el
        if ($t -match $pattern) { return $t }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $deadline)
    return Text $el
}

function Channels($window) { @(FindAllById $window 'Channel' | ForEach-Object { $_.Current.Name }) }

function NewHome([string]$name, [string]$json) {
    $dir = Join-Path ([System.IO.Path]::GetTempPath()) "cctvtray-discovery-$name-$PID"
    Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $dir | Out-Null
    if ($json) { Set-Content -Path (Join-Path $dir 'settings.json') -Value $json -Encoding UTF8 }
    return $dir
}

function StartApp([string]$cfg) {
    $env:CCTVTRAY_HOME = $cfg
    $p = Start-Process -FilePath $exe -ArgumentList @('--dev-cameras') -PassThru
    $env:CCTVTRAY_HOME = $null
    return $p
}

function ReadLog([string]$cfg) {
    Get-ChildItem (Join-Path $cfg 'logs') -Filter '*.log' | ForEach-Object {
        $s = [System.IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
        try { (New-Object System.IO.StreamReader($s)).ReadToEnd() } finally { $s.Dispose() }
    }
}

function OpenDiscovery($app, $win) {
    Click (Find $win 'DiscoverButton')
    return FindWindow $app.Id 'DiscoveryWindow'
}

# --- 1: Referenzseite; cam1 ist schon eingerichtet (mit Sitzungsparameter) ---
$existing = @{ id = [guid]::NewGuid().ToString(); name = 'HOF'; streamUrl = "$($cam1)?session=00000000-0000-0000-0000-000000000000"; enabled = $true }
$cfg1 = NewHome 'main' (@{ schemaVersion = 1; cameras = @($existing) } | ConvertTo-Json -Depth 5)
$app = StartApp $cfg1
try {
    $win = FindWindow $app.Id 'CamerasWindow'
    $dlg = OpenDiscovery $app $win
    Check 'Erkennungsdialog öffnet' $true
    SetText (Find $dlg 'DiscoveryUrl') $page
    $started = Get-Date
    Click (Find $dlg 'StartButton')
    $message = WaitText (Find $dlg 'DiscoveryMessage') 'gefunden' 30
    $seconds = ((Get-Date) - $started).TotalSeconds
    Check 'Ergebnis im Dialog (Wanduhr inkl. UI Automation)' ($seconds -le 25) ("{0:F1} s: {1}" -f $seconds, $message)
    $duration = [regex]::Match((ReadLog $cfg1), 'Erkennung für "https://hofkamera[^"]*" fertig nach (\d+[.,]\d) s')
    $logSeconds = if ($duration.Success) { [double]($duration.Groups[1].Value -replace ',', '.') } else { 99 }
    Check 'Erkennung innerhalb von 15 s laut Log' ($logSeconds -le 15) ("{0:F1} s" -f $logSeconds)

    $urls = @(FindAllById $dlg 'ResultUrl' | ForEach-Object { $_.Current.Name })
    $names = @(FindAllById $dlg 'ResultName' | ForEach-Object { Value $_ })
    $states = @(FindAllById $dlg 'ResultStatus' | ForEach-Object { $_.Current.Name })
    $toggles = @(FindAllById $dlg 'SelectToggle')
    Write-Host "      gefunden: $($urls -join ', ')"
    Check 'Mindestens ein Stream' ($urls.Count -ge 1)
    Check 'Jede URL …/hls/camN/index.m3u8' (@($urls | Where-Object { $_ -notmatch '^https://hofkamera\.weidezaun\.net/hls/cam[1-4]/index\.m3u8$' }).Count -eq 0) ($urls -join ', ')
    Check 'Keine video1_stream-Duplikate, kein session=' (@($urls | Where-Object { $_ -match 'video1_stream|session=' }).Count -eq 0)
    Check 'Jeder Stream genau einmal' (@($urls | Select-Object -Unique).Count -eq $urls.Count)
    $namesOk = $true
    for ($i = 0; $i -lt $urls.Count; $i++) {
        $n = [regex]::Match($urls[$i], '/hls/cam(\d)/').Groups[1].Value
        if ($names[$i] -ne "Cam$n") { $namesOk = $false }
    }
    Check 'Namensvorschlag CamN' $namesOk ($names -join ', ')

    $i1 = [array]::IndexOf($urls, $cam1)
    if ($i1 -ge 0) {
        Check 'cam1 als bereits eingerichtet markiert' ($states[$i1] -eq 'bereits eingerichtet') $states[$i1]
        Check 'cam1 nicht ausgewählt und gesperrt' ((-not (IsOn $toggles[$i1])) -and (-not $toggles[$i1].Current.IsEnabled))
    }
    else {
        Write-Host '      cam1 sendet gerade nicht – Markierung nicht prüfbar'
    }
    $newCount = @($states | Where-Object { $_ -eq 'neu' }).Count

    $preview = WaitText (Find $dlg 'PreviewStatus') '^(Live|Kein Signal.*)$' 40
    Check 'Vorschau der markierten Zeile' ($preview -eq 'Live') $preview

    Click (Find $dlg 'ApplyButton')
    Start-Sleep -Milliseconds 800
    $channels = Channels $win
    Check 'Übernahme ohne Duplikat' ($channels.Count -eq 1 + $newCount) ($channels -join ',')

    # Zweiter Lauf: jetzt sind alle Streams markiert; Übernehmen legt nichts an.
    $dlg = OpenDiscovery $app $win
    SetText (Find $dlg 'DiscoveryUrl') $page
    Click (Find $dlg 'StartButton')
    WaitText (Find $dlg 'DiscoveryMessage') 'gefunden' 30 | Out-Null
    $states = @(FindAllById $dlg 'ResultStatus' | ForEach-Object { $_.Current.Name })
    Check 'Zweiter Lauf: alles bereits eingerichtet' (@($states | Where-Object { $_ -ne 'bereits eingerichtet' }).Count -eq 0) ($states -join ',')
    Click (Find $dlg 'ApplyButton')
    Start-Sleep -Milliseconds 500
    Check 'Zweiter Lauf: Übernehmen ohne Auswahl meldet Fehler' ((Text (Find $dlg 'DiscoveryErrors')) -match 'mindestens') (Text (Find $dlg 'DiscoveryErrors'))
    Click (Find $dlg 'CloseButton')
    Start-Sleep -Milliseconds 500
    Check 'Zweiter Lauf: keine weiteren Kameras' ((Channels $win).Count -eq 1 + $newCount)

    Click (Find $win 'SaveButton')
    Start-Sleep -Seconds 2
    $saved = Get-Content (Join-Path $cfg1 'settings.json') -Raw | ConvertFrom-Json
    $savedUrls = @($saved.cameras | ForEach-Object streamUrl)
    Check 'settings.json ohne Duplikate' ($savedUrls.Count -eq 1 + $newCount) ($savedUrls -join ', ')
    $added = @($saved.cameras | Select-Object -Skip 1)
    Check 'sourcePageUrl gesetzt' (@($added | Where-Object { $_.sourcePageUrl -ne "$page/" }).Count -eq 0) (($added | ForEach-Object sourcePageUrl) -join ', ')
}
finally {
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
}

# --- 2: Seite ohne Streams; Abbrechen ---
$cfg2 = NewHome 'empty' $null
$app = StartApp $cfg2
try {
    $win = FindWindow $app.Id 'CamerasWindow'
    $dlg = OpenDiscovery $app $win
    SetText (Find $dlg 'DiscoveryUrl') 'https://example.com'
    Click (Find $dlg 'StartButton')
    $message = WaitText (Find $dlg 'DiscoveryMessage') 'Keine Streams' 30
    Check 'example.com → Keine Streams gefunden' ($message -eq 'Keine Streams gefunden.') $message
    $hint = Text (Find $dlg 'DiscoveryHint')
    Check 'Hinweis auf Cookie-Banner/Login' ($hint -match 'Cookie-Banner' -and $hint -match 'manuell') $hint
    Check 'Knopf „Manuell hinzufügen“ sichtbar' (-not (Find $dlg 'ManualAddButton').Current.IsOffscreen)

    # Abbrechen während des Mitschnitts.
    Click (Find $dlg 'StartButton')
    WaitText (Find $dlg 'DiscoveryProgress') 'Suche nach Streams' 30 | Out-Null
    Click (Find $dlg 'CancelDiscoveryButton')
    $message = WaitText (Find $dlg 'DiscoveryMessage') 'abgebrochen' 10
    Check 'Abbrechen meldet „abgebrochen“' ($message -match 'abgebrochen') $message
    # Latenz in der App messen; UI-Automation-Aufrufe selbst dauern hier teils Sekunden.
    $log = ReadLog $cfg2
    $requested = [regex]::Match($log, '(\d\d:\d\d:\d\d\.\d{3}) \S+ \[INF\] \S+: Erkennung: Abbruch angefordert')
    $ended = [regex]::Match($log, '(\d\d:\d\d:\d\d\.\d{3}) \S+ \[INF\] \S+: Erkennung für .* abgebrochen')
    if ($requested.Success -and $ended.Success) {
        $ms = ([TimeSpan]::Parse($ended.Groups[1].Value) - [TimeSpan]::Parse($requested.Groups[1].Value)).TotalMilliseconds
        Check 'Abbrechen beendet sofort (< 500 ms laut Log)' ($ms -lt 500) ("{0:F0} ms" -f $ms)
    }
    else {
        Check 'Abbrechen im Log' $false
    }

    # „Manuell hinzufügen“ öffnet den Kameradialog.
    Click (Find $dlg 'StartButton')
    WaitText (Find $dlg 'DiscoveryMessage') 'Keine Streams' 30 | Out-Null
    Click (Find $dlg 'ManualAddButton')
    $edit = FindWindow $app.Id 'CameraEditWindow' 10
    Check 'Manuell hinzufügen öffnet Kameradialog' ($null -ne $edit)
    Click (Find $edit 'CancelButton')
}
finally {
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
}

Write-Host ''
if ($script:failed -eq 0) { Write-Host 'ALLE PRÜFUNGEN BESTANDEN'; exit 0 }
Write-Host "$($script:failed) PRÜFUNG(EN) FEHLGESCHLAGEN"
exit 1
