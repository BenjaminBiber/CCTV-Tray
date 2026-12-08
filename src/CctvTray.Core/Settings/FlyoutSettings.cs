namespace CctvTray.Core.Settings;

/// <summary>Einstellungen des Flyouts (data-model.md › FlyoutSettings).</summary>
public sealed record FlyoutSettings
{
    /// <summary>Breite in DIP (≥ 320); die Höhe ergibt sich aus 16:9.</summary>
    public double WidthDip { get; set; } = 640;
}
