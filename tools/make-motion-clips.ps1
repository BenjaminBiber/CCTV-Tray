<#
.SYNOPSIS
    Erzeugt die synthetischen HLS-Prüfclips der Bewegungserkennung nach artifacts/motion-clips/ (specs/003 plan.md › Prüfclips).

.DESCRIPTION
    Deterministisch: feste Filter-Graphen ohne Zufall aus der Uhr, Software-Encoder libopenh264 mit festen Werten,
    bitexact. Jeder Clip liegt in einem eigenen Ordner mit index.m3u8 (VOD) und seg_NNN.ts bzw. init.mp4 und
    seg_NNN.m4s (2 s je Segment).
    Hintergrund ist ein ruhiger Farbverlauf, 1280×720 bei 15 fps.

      still-noise   30 s  Standbild mit zeitlichem Rauschen (noise=alls=12:allf=t)
      light-ramp    40 s  Standbild, Helligkeit steigt gleichmäßig an
      moving-box    30 s  bewegtes Rechteck, 3 % Bildfläche
      small-box     30 s  bewegtes Rechteck, 1 % Bildfläche
      tiny-box      30 s  langsames Rechteck, 0,17 % Bildfläche (entferntes Objekt, Empfindlichkeit 10)
      zone-only     30 s  Bewegung nur oben links (Zone x/y/w/h = 0/0/0.35/0.35)
      two-phases    55 s  10 s Ruhe, 5 s Bewegung (3 %), 40 s Ruhe
      fmp4-box      30 s  wie moving-box, aber fragmentiertes MP4 mit Init-Segment (EXT-X-MAP)
      snow          30 s  dichter Schnee (je Bild neue Flocken), sonst nichts
      snow-night    30 s  wie snow auf fast schwarzem Grund (Nacht-IR)
      snow-goat     30 s  Schnee plus langsames Rechteck, 0,7 % Bildfläche

    Die Clips werden nicht committet. Ausliefern über die App: --dev-serve-folder artifacts/motion-clips;
    <clip>/live.m3u8 spielt den Clip dann als Live-Stream ab dem ersten Abruf.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/make-motion-clips.ps1
#>
[CmdletBinding()]
param(
    [string]$Destination,
    [string]$Ffmpeg
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Destination) { $Destination = Join-Path $root 'artifacts/motion-clips' }
if (-not $Ffmpeg) { $Ffmpeg = Join-Path $root 'src/CctvTray.App/Tools/ffmpeg/ffmpeg.exe' }
if (-not (Test-Path $Ffmpeg)) { throw "ffmpeg fehlt unter $Ffmpeg – zuerst tools/fetch-ffmpeg.ps1 ausführen" }

$size = '1280x720'
$fps = 15
$background = "gradients=s=${size}:r=${fps}:c0=0x2c3e50:c1=0x7f8c8d:x0=0:y0=0:x1=1280:y1=720:speed=0:seed=1"

# Bewegte Rechtecke über overlay (wertet x/y je Frame aus; drawbox tut das nicht): 192×144 = 3 % von 1280×720,
# 96×96 = 1 %, 42×37 ≈ 0,17 %. Die Zone von zone-only reicht bis 448×252 px, das Rechteck bleibt mit Rand darin.
$clips = [ordered]@{
    'still-noise' = @{ Seconds = 30; Filter = 'noise=alls=12:allf=t' }
    # eq fehlt im LGPL-Build; geq hebt die Helligkeit in 40 s gleichmäßig um 60 Stufen (wie ziehende Wolken).
    'light-ramp'  = @{ Seconds = 40; Filter = "format=yuv420p,geq=lum='clip(lum(X,Y)+60*T/40,0,255)':cb='cb(X,Y)':cr='cr(X,Y)'" }
    'moving-box'  = @{ Seconds = 30; Box = '192x144'; X = '100+400*(1+sin(t*1.3))'; Y = '200+150*(1+cos(t*0.9))' }
    'small-box'   = @{ Seconds = 30; Box = '96x96'; X = '100+450*(1+sin(t*1.7))'; Y = '200+180*(1+cos(t*1.1))' }
    # Langsam wie ein entferntes Objekt: der Schneefilter verlangt bei Empfindlichkeit 10 Pixel-Überlappung über 3 Bilder.
    'tiny-box'    = @{ Seconds = 30; Box = '42x37'; X = '100+150*(1+sin(t*0.3))'; Y = '200+100*(1+cos(t*0.3))' }
    'zone-only'   = @{ Seconds = 30; Box = '96x96'; X = '16+160*(1+sin(t*2))'; Y = '16+60*(1+cos(t*1.5))' }
    'two-phases'  = @{ Seconds = 55; Box = '192x144'; X = '100+400*(1+sin(t*1.3))'; Y = '200+150*(1+cos(t*0.9))'; Enable = 'between(t,10,15)' }
    # Wie moving-box, aber als fragmentiertes MP4 mit Init-Segment (EXT-X-MAP), wie es viele echte Kameras liefern.
    'fmp4-box'    = @{ Seconds = 30; Box = '192x144'; X = '100+400*(1+sin(t*1.3))'; Y = '200+150*(1+cos(t*0.9))'; Fmp4 = $true }
    # Dichter Schnee: je Bild neue weiße 8×8-Flocken auf rund 4 % der Fläche (Empfindlichkeit 10, CCTV-0048).
    'snow'        = @{ Seconds = 30; Snow = $true }
    'snow-night'  = @{ Seconds = 30; Snow = $true; Night = $true }
    # Schnee plus langsames Objekt 112×59 ≈ 0,7 % – über der Mindestfläche bei Niederschlag (0,5 %).
    'snow-goat'   = @{ Seconds = 30; Snow = $true; Box = '112x59'; X = '200+20*t'; Y = '400' }
}

# Flocken: Zufall aus geq mit festem Startwert, Raster 160×90, auf 1280×720 ohne Interpolation vergrößert.
$flakes = "nullsrc=s=160x90:r=${fps},format=gray,geq=lum='if(lt(random(1),0.04),255,0)',scale=1280:720:flags=neighbor,format=yuv420p"

New-Item -ItemType Directory -Force $Destination | Out-Null
foreach ($name in $clips.Keys) {
    $clip = $clips[$name]
    $folder = Join-Path $Destination $name
    Remove-Item -Recurse -Force $folder -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $folder | Out-Null
    $ground = if ($clip.Night) { "color=c=0x101010:s=${size}:r=${fps}" } else { $background }
    $inputs = @('-f', 'lavfi', '-i', $ground)
    if ($clip.Snow) {
        $inputs += @('-f', 'lavfi', '-i', $flakes)
        $base = '[0:v]format=yuv420p[g]'
        if ($clip.Box) {
            $inputs += @('-f', 'lavfi', '-i', "color=c=white:s=$($clip.Box):r=$fps")
            $base = "[0:v][2:v]overlay=x='$($clip.X)':y='$($clip.Y)':eval=frame,format=yuv420p[g]"
        }
        $graph = "$base;[1:v]format=yuv420p[f];[g][f]blend=all_mode=lighten,format=yuv420p[v]"
    } elseif ($clip.Box) {
        $inputs += @('-f', 'lavfi', '-i', "color=c=white:s=$($clip.Box):r=$fps")
        $enable = if ($clip.Enable) { ":enable='$($clip.Enable)'" } else { '' }
        $graph = "[0:v][1:v]overlay=x='$($clip.X)':y='$($clip.Y)':eval=frame$enable,format=yuv420p[v]"
    } else {
        $graph = "[0:v]$($clip.Filter),format=yuv420p[v]"
    }
    $args = @('-hide_banner', '-loglevel', 'error', '-y') + $inputs + @(
        '-filter_complex', $graph, '-map', '[v]',
        '-t', $clip.Seconds,
        '-c:v', 'libopenh264', '-b:v', '2M', '-g', (2 * $fps), '-threads', '1',
        '-fflags', '+bitexact', '-flags:v', '+bitexact', '-map_metadata', '-1',
        '-f', 'hls', '-hls_time', '2', '-hls_playlist_type', 'vod'
    )
    if ($clip.Fmp4) {
        $args += @('-hls_segment_type', 'fmp4', '-hls_fmp4_init_filename', 'init.mp4', '-hls_segment_filename', 'seg_%03d.m4s')
    } else {
        $args += @('-hls_segment_filename', 'seg_%03d.ts')
    }
    $args += 'index.m3u8'
    # Relative Namen im Clipordner: ffmpeg legt init.mp4 sonst im aktuellen Verzeichnis ab.
    Push-Location $folder
    try {
        & $Ffmpeg @args
        if ($LASTEXITCODE -ne 0) { throw "ffmpeg für $name fehlgeschlagen (Code $LASTEXITCODE)" }
    }
    finally {
        Pop-Location
    }
    $segments = @(Get-ChildItem $folder -Filter 'seg_*').Count
    Write-Host ("{0,-12} {1,3} s  {2,2} Segmente" -f $name, $clip.Seconds, $segments)
}

Write-Host "Clips liegen in $Destination"
