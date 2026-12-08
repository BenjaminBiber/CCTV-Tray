namespace CctvTray.Core.Streaming;

/// <summary>Art eines Aufnahmegeräts aus der DirectShow-Geräteliste.</summary>
public enum CaptureDeviceKind
{
    /// <summary>Kamera bzw. Videoquelle.</summary>
    Video,

    /// <summary>Mikrofon bzw. Audioquelle.</summary>
    Audio,
}
