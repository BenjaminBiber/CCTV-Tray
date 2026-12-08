namespace CctvTray.Core.Placement;

/// <summary>Ergebnis von <see cref="FlyoutPlacement.Compute"/>.</summary>
/// <param name="Rect">Fensterrechteck in physischen Pixeln.</param>
/// <param name="Corner">Ecke, in der das Flyout verankert ist.</param>
public sealed record PlacementResult(PixelRect Rect, Corner Corner);
