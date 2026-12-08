<#
.SYNOPSIS
    Erzeugt die Retro-Kamera-Icons (tray-light.ico, tray-dark.ico, app.ico und die -live-Varianten).

.DESCRIPTION
    Zeichnet eine 16x16-Pixel-Art-Überwachungskamera (Gehäuse, Objektiv, roter REC-Punkt,
    Wandhalterung) auf transparentem Grund und schreibt Multi-Size-ICO-Dateien mit
    PNG-Einträgen (16/20/24/32/48/256 px). Jede Größe wird aus demselben Raster mit
    ganzzahligen Zellgrenzen gezeichnet (kein Resampling, keine Glättung).

    Varianten:
      tray-light.ico  helle Farben, für dunkle Taskleiste
      tray-dark.ico   dunkle Farben, für helle Taskleiste
      app.ico         neutrale Farben mit dunkler Kontur (Exe-Icon, Fenster)
      tray-light-live.ico, tray-dark-live.ico
                      wie die Tray-Varianten, zusätzlich roter Punkt unten rechts (während des Sendens)

    Deterministisch: keine Zufallswerte, keine Zeitstempel; ein erneuter Lauf liefert
    byteidentische Dateien.

.PARAMETER OutDir
    Zielordner. Standard: src/CctvTray.App/Assets relativ zum Repo.
#>
[CmdletBinding()]
param(
    [string] $OutDir
)

$ErrorActionPreference = 'Stop'
if (-not $OutDir) {
    $OutDir = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..\src\CctvTray.App\Assets'
}
Add-Type -AssemblyName System.Drawing

$sizes = 16, 20, 24, 32, 48, 256
$grid = 16

# Zeichenanweisungen im 16x16-Raster: x, y, Breite, Höhe, Farbschlüssel (spätere überdecken frühere).
$shapes = @(
    ,@(1, 2, 12, 8, 'O')    # Gehäuse, Kontur
    ,@(2, 3, 10, 6, 'B')    # Gehäuse, Fläche
    ,@(2, 3, 10, 1, 'H')    # Lichtkante oben
    ,@(2, 8, 10, 1, 'S')    # Schatten unten
    ,@(12, 4, 4, 4, 'O')    # Objektivtubus, Kontur
    ,@(13, 5, 2, 2, 'L')    # Linse
    ,@(13, 5, 1, 1, 'G')    # Glanzpunkt
    ,@(3, 4, 2, 2, 'R')     # REC-Punkt
    ,@(4, 10, 1, 2, 'O')    # Halterung, Kontur links
    ,@(8, 10, 1, 2, 'O')    # Halterung, Kontur rechts
    ,@(5, 10, 3, 2, 'M')    # Halterung, Fläche
    ,@(2, 12, 9, 3, 'O')    # Wandplatte, Kontur
    ,@(3, 13, 7, 1, 'M')    # Wandplatte, Fläche
)

# Live-Punkt unten rechts (nur in den -live-Varianten): Kontur in Gehäusekontur-Farbe, Fläche rot.
$liveShapes = @(
    ,@(11, 10, 5, 5, 'O')   # Live-Punkt, Kontur
    ,@(12, 11, 3, 3, 'V')   # Live-Punkt, Fläche
)

$palettes = [ordered]@{
    'tray-light.ico'      = @{ O = '#F5F5F5'; B = '#9AA3AD'; H = '#CBD2D9'; S = '#6E7781'; M = '#C4CAD1'; L = '#1B1F23'; G = '#7FD8FF'; R = '#FF3B30'; V = '#FF2020' }
    'tray-dark.ico'       = @{ O = '#1E2227'; B = '#5B636D'; H = '#87919B'; S = '#3F464E'; M = '#2E343B'; L = '#0D0F11'; G = '#7FD8FF'; R = '#E02020'; V = '#E60000' }
    'app.ico'             = @{ O = '#14181C'; B = '#8A939D'; H = '#C5CCD3'; S = '#5C646D'; M = '#3A4149'; L = '#0A0C0E'; G = '#6FE0FF'; R = '#FF2D2D'; V = '#FF2D2D' }
    'tray-light-live.ico' = @{ Base = 'tray-light.ico'; Live = $true }
    'tray-dark-live.ico'  = @{ Base = 'tray-dark.ico'; Live = $true }
}

function ConvertTo-Argb([string] $hex) {
    [System.Drawing.Color]::FromArgb(255, [Convert]::ToInt32($hex.Substring(1, 2), 16),
        [Convert]::ToInt32($hex.Substring(3, 2), 16), [Convert]::ToInt32($hex.Substring(5, 2), 16))
}

function New-Cells([hashtable] $palette, [bool] $live = $false) {
    $cells = New-Object 'System.Drawing.Color[,]' $grid, $grid   # Standard: transparent (alle 0)
    $all = if ($live) { $shapes + $liveShapes } else { $shapes }
    foreach ($s in $all) {
        $color = ConvertTo-Argb $palette[$s[4]]
        for ($y = $s[1]; $y -lt $s[1] + $s[3]; $y++) {
            for ($x = $s[0]; $x -lt $s[0] + $s[2]; $x++) { $cells[$x, $y] = $color }
        }
    }
    , $cells
}

function New-PngBytes($cells, [int] $size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        try {
            $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::None
            $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
            $g.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
            $g.Clear([System.Drawing.Color]::Transparent)
            for ($y = 0; $y -lt $grid; $y++) {
                for ($x = 0; $x -lt $grid; $x++) {
                    $c = $cells[$x, $y]
                    if ($c.A -eq 0) { continue }
                    $x0 = [int][Math]::Floor($x * $size / $grid)
                    $x1 = [int][Math]::Floor(($x + 1) * $size / $grid)
                    $y0 = [int][Math]::Floor($y * $size / $grid)
                    $y1 = [int][Math]::Floor(($y + 1) * $size / $grid)
                    $brush = New-Object System.Drawing.SolidBrush $c
                    try { $g.FillRectangle($brush, $x0, $y0, $x1 - $x0, $y1 - $y0) } finally { $brush.Dispose() }
                }
            }
        } finally { $g.Dispose() }
        $ms = New-Object System.IO.MemoryStream
        try {
            $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
            , $ms.ToArray()
        } finally { $ms.Dispose() }
    } finally { $bmp.Dispose() }
}

function Write-Ico([string] $path, [object[]] $pngs, [int[]] $dims) {
    $ms = New-Object System.IO.MemoryStream
    $w = New-Object System.IO.BinaryWriter $ms
    try {
        $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$dims.Count)   # ICONDIR
        $offset = 6 + 16 * $dims.Count
        for ($i = 0; $i -lt $dims.Count; $i++) {
            $d = $dims[$i]
            $w.Write([byte]($(if ($d -ge 256) { 0 } else { $d })))   # Breite (0 = 256)
            $w.Write([byte]($(if ($d -ge 256) { 0 } else { $d })))   # Höhe
            $w.Write([byte]0); $w.Write([byte]0)                      # Paletten-Farben, reserviert
            $w.Write([uint16]1); $w.Write([uint16]32)                 # Planes, Bit-Tiefe
            $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
            $offset += $pngs[$i].Length
        }
        foreach ($p in $pngs) { $w.Write([byte[]]$p) }
        $w.Flush()
        [System.IO.File]::WriteAllBytes($path, $ms.ToArray())
    } finally { $w.Dispose(); $ms.Dispose() }
}

$null = New-Item -ItemType Directory -Force -Path $OutDir
$OutDir = (Resolve-Path $OutDir).Path

foreach ($name in $palettes.Keys) {
    $entry = $palettes[$name]
    $cells = if ($entry.ContainsKey('Base')) { New-Cells $palettes[$entry.Base] $entry.Live } else { New-Cells $entry }
    $pngs = foreach ($size in $sizes) { , (New-PngBytes $cells $size) }
    Write-Ico (Join-Path $OutDir $name) @($pngs) $sizes
    Write-Host "geschrieben: $(Join-Path $OutDir $name) ($($sizes -join '/') px)"
}
