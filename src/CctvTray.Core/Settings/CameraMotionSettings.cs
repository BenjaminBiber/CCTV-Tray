namespace CctvTray.Core.Settings;

/// <summary>Bewegungserkennung einer Kamera (<c>cameras[].motion</c>, specs/003 › CameraMotionSettings).</summary>
public sealed record CameraMotionSettings
{
    /// <summary>Höchstzahl der Ignorier-Zonen.</summary>
    public const int MaxIgnoreZones = 8;

    /// <summary>„Bewegung erkennen“; Standard aus.</summary>
    public bool Enabled { get; set; }

    /// <summary>Empfindlichkeit 1 (niedrig) bis 10 (hoch).</summary>
    public int Sensitivity { get; set; } = 5;

    /// <summary>Bis zu 8 Rechtecke, in denen keine Bewegung gemeldet wird.</summary>
    public IReadOnlyList<IgnoreZone> IgnoreZones { get; set; } = [];
}
