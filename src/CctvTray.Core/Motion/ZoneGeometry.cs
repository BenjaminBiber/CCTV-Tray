using CctvTray.Core.Settings;

namespace CctvTray.Core.Motion;

/// <summary>
/// Geometrie des Zonen-Editors (specs/003 US3): Umrechnung zwischen Anzeige-Pixeln und relativen Koordinaten 0–1,
/// Begrenzen auf das Bild, Mindestgröße, Treffertest mit Ziehgriffen, Verschieben und Größe ändern.
/// </summary>
public static class ZoneGeometry
{
    /// <summary>Mindestgröße einer Zone je Achse, relativ zum Bild (2 % ≈ 3 Pixel des Analyse-Rasters).</summary>
    public const double MinRelativeSize = 0.02;

    /// <summary>Nachkommastellen der gespeicherten relativen Werte.</summary>
    public const int Decimals = 4;

    /// <summary>Rechnet eine gespeicherte Zone in Anzeige-Pixel um.</summary>
    /// <param name="zone">Zone mit relativen Werten.</param>
    /// <param name="imageWidth">Breite des angezeigten Bilds.</param>
    /// <param name="imageHeight">Höhe des angezeigten Bilds.</param>
    /// <returns>Rechteck in Pixeln, auf das Bild begrenzt.</returns>
    public static ZoneRect ToPixels(IgnoreZone zone, double imageWidth, double imageHeight)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var rect = new ZoneRect(zone.X * imageWidth, zone.Y * imageHeight, zone.Width * imageWidth, zone.Height * imageHeight);
        return Clamp(rect, imageWidth, imageHeight);
    }

    /// <summary>Rechnet ein Rechteck in Anzeige-Pixeln in eine Zone mit relativen Werten 0–1 um.</summary>
    /// <param name="rect">Rechteck in Pixeln.</param>
    /// <param name="imageWidth">Breite des angezeigten Bilds.</param>
    /// <param name="imageHeight">Höhe des angezeigten Bilds.</param>
    /// <returns>Zone, auf das Bild begrenzt und auf <see cref="Decimals"/> Stellen gerundet.</returns>
    public static IgnoreZone ToRelative(ZoneRect rect, double imageWidth, double imageHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageHeight);
        var c = Clamp(rect, imageWidth, imageHeight);
        var x = Round(c.X / imageWidth);
        var y = Round(c.Y / imageHeight);
        return new IgnoreZone
        {
            X = x,
            Y = y,
            Width = Math.Min(Round(c.Width / imageWidth), 1 - x),
            Height = Math.Min(Round(c.Height / imageHeight), 1 - y),
        };
    }

    /// <summary>Begrenzt ein Rechteck auf das Bild (Schnittmenge); negative Größen werden zu 0.</summary>
    /// <param name="rect">Rechteck.</param>
    /// <param name="imageWidth">Breite des Bilds.</param>
    /// <param name="imageHeight">Höhe des Bilds.</param>
    /// <returns>Begrenztes Rechteck.</returns>
    public static ZoneRect Clamp(ZoneRect rect, double imageWidth, double imageHeight)
    {
        var left = Math.Clamp(Math.Min(rect.X, rect.Right), 0, imageWidth);
        var right = Math.Clamp(Math.Max(rect.X, rect.Right), 0, imageWidth);
        var top = Math.Clamp(Math.Min(rect.Y, rect.Bottom), 0, imageHeight);
        var bottom = Math.Clamp(Math.Max(rect.Y, rect.Bottom), 0, imageHeight);
        return new ZoneRect(left, top, right - left, bottom - top);
    }

    /// <summary>Rechteck aus Start- und Endpunkt eines Aufziehens, in beliebiger Richtung, auf das Bild begrenzt.</summary>
    /// <param name="x0">Startpunkt x.</param>
    /// <param name="y0">Startpunkt y.</param>
    /// <param name="x1">Endpunkt x.</param>
    /// <param name="y1">Endpunkt y.</param>
    /// <param name="imageWidth">Breite des Bilds.</param>
    /// <param name="imageHeight">Höhe des Bilds.</param>
    /// <returns>Rechteck.</returns>
    public static ZoneRect FromDrag(double x0, double y0, double x1, double y1, double imageWidth, double imageHeight) =>
        Clamp(new ZoneRect(x0, y0, x1 - x0, y1 - y0), imageWidth, imageHeight);

    /// <summary>Gibt an, ob ein Rechteck die Mindestgröße erreicht (sonst wird es beim Aufziehen verworfen).</summary>
    /// <param name="rect">Rechteck in Pixeln.</param>
    /// <param name="imageWidth">Breite des Bilds.</param>
    /// <param name="imageHeight">Höhe des Bilds.</param>
    /// <returns><c>true</c>, wenn Breite und Höhe mindestens <see cref="MinRelativeSize"/> des Bilds sind.</returns>
    public static bool IsLargeEnough(ZoneRect rect, double imageWidth, double imageHeight) =>
        rect.Width >= MinWidth(imageWidth) && rect.Height >= MinHeight(imageHeight);

    /// <summary>Verschiebt ein Rechteck; die Größe bleibt, die Lage wird auf das Bild begrenzt.</summary>
    /// <param name="rect">Rechteck.</param>
    /// <param name="dx">Verschiebung x.</param>
    /// <param name="dy">Verschiebung y.</param>
    /// <param name="imageWidth">Breite des Bilds.</param>
    /// <param name="imageHeight">Höhe des Bilds.</param>
    /// <returns>Verschobenes Rechteck.</returns>
    public static ZoneRect Move(ZoneRect rect, double dx, double dy, double imageWidth, double imageHeight)
    {
        var width = Math.Min(rect.Width, imageWidth);
        var height = Math.Min(rect.Height, imageHeight);
        return new ZoneRect(
            Math.Clamp(rect.X + dx, 0, imageWidth - width),
            Math.Clamp(rect.Y + dy, 0, imageHeight - height),
            width,
            height);
    }

    /// <summary>
    /// Zieht eine Ecke auf einen Punkt; die gegenüberliegende Ecke bleibt fest. Der Punkt wird auf das Bild begrenzt
    /// und die Mindestgröße eingehalten.
    /// </summary>
    /// <param name="rect">Rechteck.</param>
    /// <param name="handle">Gezogene Ecke; <see cref="ZoneHandle.Move"/> lässt das Rechteck unverändert.</param>
    /// <param name="x">Neuer Punkt x.</param>
    /// <param name="y">Neuer Punkt y.</param>
    /// <param name="imageWidth">Breite des Bilds.</param>
    /// <param name="imageHeight">Höhe des Bilds.</param>
    /// <returns>Geändertes Rechteck.</returns>
    public static ZoneRect Resize(ZoneRect rect, ZoneHandle handle, double x, double y, double imageWidth, double imageHeight)
    {
        if (handle == ZoneHandle.Move)
        {
            return rect;
        }

        var minW = MinWidth(imageWidth);
        var minH = MinHeight(imageHeight);
        x = Math.Clamp(x, 0, imageWidth);
        y = Math.Clamp(y, 0, imageHeight);
        double left = rect.X, top = rect.Y, right = rect.Right, bottom = rect.Bottom;
        switch (handle)
        {
            case ZoneHandle.TopLeft:
                left = Math.Min(x, right - minW);
                top = Math.Min(y, bottom - minH);
                break;
            case ZoneHandle.TopRight:
                right = Math.Max(x, left + minW);
                top = Math.Min(y, bottom - minH);
                break;
            case ZoneHandle.BottomLeft:
                left = Math.Min(x, right - minW);
                bottom = Math.Max(y, top + minH);
                break;
            case ZoneHandle.BottomRight:
                right = Math.Max(x, left + minW);
                bottom = Math.Max(y, top + minH);
                break;
        }

        return new ZoneRect(left, top, right - left, bottom - top);
    }

    /// <summary>
    /// Sucht die Zone unter einem Punkt. Später gezeichnete Zonen liegen oben und gewinnen; Ecken haben Vorrang vor
    /// der Fläche.
    /// </summary>
    /// <param name="zones">Zonen in Pixeln, in Zeichenreihenfolge.</param>
    /// <param name="x">Punkt x.</param>
    /// <param name="y">Punkt y.</param>
    /// <param name="handleRadius">Abstand, in dem eine Ecke als getroffen gilt.</param>
    /// <returns>Treffer oder <c>null</c>.</returns>
    public static ZoneHit? HitTest(IReadOnlyList<ZoneRect> zones, double x, double y, double handleRadius)
    {
        ArgumentNullException.ThrowIfNull(zones);
        for (var i = zones.Count - 1; i >= 0; i--)
        {
            var z = zones[i];
            if (Near(z.X, z.Y))
            {
                return new ZoneHit(i, ZoneHandle.TopLeft);
            }

            if (Near(z.Right, z.Y))
            {
                return new ZoneHit(i, ZoneHandle.TopRight);
            }

            if (Near(z.X, z.Bottom))
            {
                return new ZoneHit(i, ZoneHandle.BottomLeft);
            }

            if (Near(z.Right, z.Bottom))
            {
                return new ZoneHit(i, ZoneHandle.BottomRight);
            }

            if (z.Contains(x, y))
            {
                return new ZoneHit(i, ZoneHandle.Move);
            }
        }

        return null;

        bool Near(double cx, double cy) => Math.Abs(x - cx) <= handleRadius && Math.Abs(y - cy) <= handleRadius;
    }

    private static double MinWidth(double imageWidth) => MinRelativeSize * imageWidth;

    private static double MinHeight(double imageHeight) => MinRelativeSize * imageHeight;

    private static double Round(double value) => Math.Clamp(Math.Round(value, Decimals, MidpointRounding.AwayFromZero), 0, 1);
}
