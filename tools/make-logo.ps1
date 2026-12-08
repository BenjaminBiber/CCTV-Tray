<#
.SYNOPSIS
    Erzeugt das README-Logo docs/logo-light.png und docs/logo-dark.png.

.DESCRIPTION
    Liest das 32-px-Bild aus src/CctvTray.App/Assets/app.ico (Pixel-Art-Kamera aus tools/make-icons.ps1),
    vergrößert es per Nearest-Neighbor auf 128 px und setzt rechts daneben den Schriftzug „CCTV TRAY“ in
    VT323 (src/CctvTray.App/Web/wwwroot/fonts/VT323-Regular.ttf, per PrivateFontCollection).
    Transparenter Hintergrund, 640x160 px, Text ohne Kantenglättung (SingleBitPerPixelGridFit).

    Varianten:
      logo-light.png  dunkle Schrift, für helles GitHub-Theme
      logo-dark.png   Phosphor-Grün, für dunkles GitHub-Theme

    Deterministisch: keine Zufallswerte, keine Zeitstempel; ein erneuter Lauf liefert byteidentische Dateien.

.PARAMETER OutDir
    Zielordner. Standard: docs relativ zum Repo.
#>
[CmdletBinding()]
param(
    [string] $OutDir
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
if (-not $OutDir) { $OutDir = Join-Path $root 'docs' }
Add-Type -AssemblyName System.Drawing

$width = 640
$height = 160
$iconSize = 128
$iconSource = 32

function Get-IconBitmap([string] $path, [int] $size) {
    # ICO mit PNG-Einträgen (siehe make-icons.ps1): Eintrag der gewünschten Größe heraussuchen.
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $count = [BitConverter]::ToUInt16($bytes, 4)
    for ($i = 0; $i -lt $count; $i++) {
        $entry = 6 + 16 * $i
        $w = if ($bytes[$entry] -eq 0) { 256 } else { $bytes[$entry] }
        if ($w -ne $size) { continue }
        $length = [BitConverter]::ToInt32($bytes, $entry + 8)
        $offset = [BitConverter]::ToInt32($bytes, $entry + 12)
        $ms = New-Object System.IO.MemoryStream (, $bytes[$offset..($offset + $length - 1)])
        return New-Object System.Drawing.Bitmap $ms
    }
    throw "Kein $size-px-Eintrag in $path"
}

function ConvertTo-Argb([string] $hex) {
    [System.Drawing.Color]::FromArgb(255, [Convert]::ToInt32($hex.Substring(1, 2), 16),
        [Convert]::ToInt32($hex.Substring(3, 2), 16), [Convert]::ToInt32($hex.Substring(5, 2), 16))
}

$fonts = New-Object System.Drawing.Text.PrivateFontCollection
$fonts.AddFontFile((Join-Path $root 'src/CctvTray.App/Web/wwwroot/fonts/VT323-Regular.ttf'))
$family = $fonts.Families[0]
$icon = Get-IconBitmap (Join-Path $root 'src/CctvTray.App/Assets/app.ico') $iconSource

$variants = [ordered]@{
    'logo-light.png' = '#14181C'
    'logo-dark.png'  = '#33FF66'
}

$null = New-Item -ItemType Directory -Force -Path $OutDir
try {
    foreach ($name in $variants.Keys) {
        $bmp = New-Object System.Drawing.Bitmap $width, $height, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        try {
            $g.Clear([System.Drawing.Color]::Transparent)
            $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
            $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
            $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::None
            $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::SingleBitPerPixelGridFit
            $top = [int](($height - $iconSize) / 2)
            $g.DrawImage($icon, (New-Object System.Drawing.Rectangle 8, $top, $iconSize, $iconSize))

            $font = New-Object System.Drawing.Font $family, 112, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
            $brush = New-Object System.Drawing.SolidBrush (ConvertTo-Argb $variants[$name])
            try {
                $format = New-Object System.Drawing.StringFormat
                $format.LineAlignment = [System.Drawing.StringAlignment]::Center
                $area = New-Object System.Drawing.RectangleF 152, 0, ($width - 152), $height
                $g.DrawString('CCTV TRAY', $font, $brush, $area, $format)
            } finally { $brush.Dispose(); $font.Dispose() }
        } finally { $g.Dispose() }
        $path = Join-Path $OutDir $name
        $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        Write-Host "geschrieben: $path (${width}x$height px)"
    }
} finally { $icon.Dispose(); $fonts.Dispose() }
