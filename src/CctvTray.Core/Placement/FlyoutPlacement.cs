namespace CctvTray.Core.Placement;

/// <summary>
/// Berechnet Größe und Position des Flyouts an der Taskleiste (data-model.md › 6.6, research.md › R4).
/// </summary>
public static class FlyoutPlacement
{
    /// <summary>Mindestbreite in DIP (FlyoutSettings.widthDip).</summary>
    public const double MinWidthDip = 320;

    /// <summary>Abstand zum Rand bzw. zur Taskleiste in DIP.</summary>
    public const double MarginDip = 8;

    /// <summary>Höchster Anteil der Arbeitsfläche, den das Flyout belegen darf.</summary>
    public const double MaxWorkAreaFraction = 0.8;

    private enum Edge { Bottom, Top, Left, Right }

    /// <summary>Berechnet das Fensterrechteck in physischen Pixeln und die Ankerecke.</summary>
    /// <param name="input">Monitor-, Arbeits-, Taskleisten- und Icon-Rechtecke samt DPI.</param>
    /// <returns>Rechteck und Ecke.</returns>
    public static PlacementResult Compute(PlacementInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var dpi = input.DpiScale > 0 ? input.DpiScale : 1.0;
        var (edge, area) = ResolveEdgeAndArea(input);

        var maxWidthPx = MaxWidthPx(area);
        var widthPx = Math.Min(Math.Max(input.RequestedWidthDip, MinWidthDip) * dpi, maxWidthPx);
        var width = (int)Math.Round(widthPx);
        var height = (int)Math.Round(widthPx * 9.0 / 16.0);
        var margin = (int)Math.Round(MarginDip * dpi);

        var corner = ResolveCorner(edge, input.IconRect, input.MonitorRect);
        var right = corner is Corner.BottomRight or Corner.TopRight;
        var bottom = corner is Corner.BottomRight or Corner.BottomLeft;

        var left = right ? area.Right - margin - width : area.Left + margin;
        var top = bottom ? area.Bottom - margin - height : area.Top + margin;
        return new PlacementResult(new PixelRect(left, top, left + width, top + height), corner);
    }

    /// <summary>Größte erlaubte Breite in Pixeln: 80 % der Fläche bei 16:9.</summary>
    /// <param name="area">Arbeitsfläche.</param>
    /// <returns>Breite in physischen Pixeln.</returns>
    public static double MaxWidthPx(PixelRect area) =>
        Math.Min(area.Width, area.Height * 16.0 / 9.0) * MaxWorkAreaFraction;

    private static (Edge Edge, PixelRect Area)ResolveEdgeAndArea(PlacementInput input)
    {
        var m = input.MonitorRect;
        var w = input.WorkRect;
        if (w.Bottom < m.Bottom) return (Edge.Bottom, w);
        if (w.Top > m.Top) return (Edge.Top, w);
        if (w.Left > m.Left) return (Edge.Left, w);
        if (w.Right < m.Right) return (Edge.Right, w);

        // Auto-Hide: Arbeitsfläche = Monitor, Taskleistendicke trotzdem freihalten.
        if (input.TaskbarRect is not { } t) return (Edge.Bottom, w);
        if (t.Width >= t.Height)
        {
            return t.CenterY < m.CenterY
                ? (Edge.Top, w with { Top = w.Top + t.Height })
                : (Edge.Bottom, w with { Bottom = w.Bottom - t.Height });
        }

        return t.CenterX < m.CenterX
            ? (Edge.Left, w with { Left = w.Left + t.Width })
            : (Edge.Right, w with { Right = w.Right - t.Width });
    }

    private static Corner ResolveCorner(Edge edge, PixelRect? icon, PixelRect monitor)
    {
        switch (edge)
        {
            case Edge.Bottom:
            case Edge.Top:
            {
                var trayRight = icon is not { } i || i.CenterX >= monitor.CenterX;
                return edge == Edge.Bottom
                    ? trayRight ? Corner.BottomRight : Corner.BottomLeft
                    : trayRight ? Corner.TopRight : Corner.TopLeft;
            }

            default:
            {
                var trayBottom = icon is not { } i || i.CenterY >= monitor.CenterY;
                return edge == Edge.Left
                    ? trayBottom ? Corner.BottomLeft : Corner.TopLeft
                    : trayBottom ? Corner.BottomRight : Corner.TopRight;
            }
        }
    }
}
