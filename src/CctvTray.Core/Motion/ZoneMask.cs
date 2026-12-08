using CctvTray.Core.Settings;

namespace CctvTray.Core.Motion;

/// <summary>Maske der Ignorier-Zonen auf dem Analyse-Raster; Kanten werden kaufmännisch aufs Raster gerundet.</summary>
public sealed class ZoneMask
{
    private readonly bool[] _ignored;

    /// <summary>Baut die Maske.</summary>
    /// <param name="zones">Ignorier-Zonen in relativen Koordinaten; Werte außerhalb 0–1 werden begrenzt.</param>
    /// <param name="width">Breite des Rasters in Pixeln.</param>
    /// <param name="height">Höhe des Rasters in Pixeln.</param>
    public ZoneMask(IEnumerable<IgnoreZone>? zones, int width = MotionDetector.FrameWidth, int height = MotionDetector.FrameHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        _ignored = new bool[width * height];

        foreach (var zone in zones ?? [])
        {
            if (zone is null)
            {
                continue;
            }

            var x0 = ToGrid(zone.X, width);
            var x1 = ToGrid(zone.X + zone.Width, width);
            var y0 = ToGrid(zone.Y, height);
            var y1 = ToGrid(zone.Y + zone.Height, height);
            for (var y = y0; y < y1; y++)
            {
                Array.Fill(_ignored, true, (y * width) + x0, Math.Max(0, x1 - x0));
            }
        }

        IgnoredCount = _ignored.Count(i => i);
    }

    /// <summary>Breite des Rasters.</summary>
    public int Width { get; }

    /// <summary>Höhe des Rasters.</summary>
    public int Height { get; }

    /// <summary>Anzahl ignorierter Pixel (überlappende Zonen zählen einmal).</summary>
    public int IgnoredCount { get; }

    /// <summary>Gibt an, ob ein Pixel ignoriert wird.</summary>
    /// <param name="x">Spalte.</param>
    /// <param name="y">Zeile.</param>
    /// <returns><c>true</c>, wenn das Pixel in einer Ignorier-Zone liegt.</returns>
    public bool IsIgnored(int x, int y) => _ignored[(y * Width) + x];

    /// <summary>Gibt an, ob das Pixel mit dem linearen Index ignoriert wird.</summary>
    /// <param name="index">Index <c>y * Width + x</c>.</param>
    /// <returns><c>true</c>, wenn das Pixel in einer Ignorier-Zone liegt.</returns>
    public bool IsIgnored(int index) => _ignored[index];

    private static int ToGrid(double relative, int size)
    {
        var value = double.IsNaN(relative) ? 0 : Math.Clamp(relative, 0, 1);
        return (int)Math.Round(value * size, MidpointRounding.AwayFromZero);
    }
}
