namespace CctvTray.Core.Settings;

/// <summary>Einstellungen für das Senden der eigenen Webcam (data-model.md › StreamSettings).</summary>
public sealed record StreamSettings
{
    /// <summary>Standard-Port des HTTP-Servers.</summary>
    public const int DefaultPort = 47110;

    /// <summary>Name der Webcam, wie ffmpeg/DirectShow ihn meldet; <c>null</c> = noch nicht gewählt.</summary>
    public string? VideoDevice { get; set; }

    /// <summary>Name des Mikrofons; <c>null</c> = kein Ton.</summary>
    public string? AudioDevice { get; set; }

    /// <summary>Auflösung.</summary>
    public StreamQuality Quality { get; set; } = StreamQuality.P720;

    /// <summary>HTTP-Port (1024–65535).</summary>
    public int Port { get; set; } = DefaultPort;

    /// <summary>Geheimer Token im Link (Base64url, ≥ 22 Zeichen); <c>null</c> = wird beim ersten Senden erzeugt.</summary>
    public string? Token { get; set; }

    /// <summary>Bevorzugte LAN-IPv4-Adresse; <c>null</c> = automatisch.</summary>
    public string? BindAddress { get; set; }
}
