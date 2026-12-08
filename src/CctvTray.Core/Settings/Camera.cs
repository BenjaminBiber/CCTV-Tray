namespace CctvTray.Core.Settings;

/// <summary>Eine konfigurierte Kamera (data-model.md › Camera).</summary>
public sealed record Camera
{
    /// <summary>Stabile, vom System vergebene ID.</summary>
    public Guid Id { get; set; }

    /// <summary>Anzeigename (1–40 Zeichen).</summary>
    public string Name { get; set; } = "";

    /// <summary>Absolute http/https-URL der HLS-Playlist.</summary>
    public string StreamUrl { get; set; } = "";

    /// <summary>Deaktivierte Kameras belegen keinen Kanal.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Seite, aus der die Kamera erkannt wurde (nur Info).</summary>
    public string? SourcePageUrl { get; set; }

    /// <summary>Bewegungserkennung; fehlt der Abschnitt, gelten die Standardwerte (aus).</summary>
    public CameraMotionSettings Motion { get; set; } = new();
}
