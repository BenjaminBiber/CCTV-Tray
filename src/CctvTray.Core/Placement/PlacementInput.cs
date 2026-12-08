namespace CctvTray.Core.Placement;

/// <summary>Eingabe für <see cref="FlyoutPlacement.Compute"/> (data-model.md › 6.6).</summary>
/// <param name="IconRect">Rechteck des Tray-Icons; <c>null</c>, wenn nicht ermittelbar (Überlauf-Bereich).</param>
/// <param name="MonitorRect">Gesamtfläche des Zielmonitors (<c>rcMonitor</c>).</param>
/// <param name="WorkRect">Arbeitsfläche des Zielmonitors (<c>rcWork</c>).</param>
/// <param name="TaskbarRect">Rechteck der Taskleiste (<c>ABM_GETTASKBARPOS</c>); nötig bei Auto-Hide.</param>
/// <param name="DpiScale">DPI-Faktor des Zielmonitors (1.0 = 96 DPI).</param>
/// <param name="RequestedWidthDip">Gewünschte Breite in DIP (FlyoutSettings.widthDip).</param>
public sealed record PlacementInput(
    PixelRect? IconRect,
    PixelRect MonitorRect,
    PixelRect WorkRect,
    PixelRect? TaskbarRect,
    double DpiScale,
    double RequestedWidthDip);
