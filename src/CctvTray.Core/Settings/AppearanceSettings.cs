namespace CctvTray.Core.Settings;

/// <summary>Darstellung des Monitors (data-model.md › AppearanceSettings).</summary>
public sealed record AppearanceSettings
{
    /// <summary>Farblook.</summary>
    public ColorLook ColorLook { get; set; } = ColorLook.Original;

    /// <summary>OSD einblenden.</summary>
    public bool Osd { get; set; } = true;

    /// <summary>Scanlines anzeigen.</summary>
    public bool Scanlines { get; set; } = true;

    /// <summary>Wölbung und Vignette anzeigen.</summary>
    public bool Curvature { get; set; } = true;

    /// <summary>Flackern anzeigen.</summary>
    public bool Flicker { get; set; } = true;

    /// <summary>Störung beim Kanalwechsel anzeigen.</summary>
    public bool SwitchGlitch { get; set; } = true;
}
