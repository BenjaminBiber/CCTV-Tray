using CctvTray.Core.Settings;

namespace CctvTray.Core.Bridge;

/// <summary>Host → Web <c>config</c>: Kameras und Einstellungen; das Raster wird neu aufgebaut.</summary>
/// <param name="Cameras">Aktivierte Kameras in Kanalreihenfolge.</param>
/// <param name="Appearance">Darstellung.</param>
/// <param name="Playback">Zeiten für die Wiedergabe.</param>
public sealed record ConfigMessage(
    IReadOnlyList<BridgeCamera> Cameras,
    AppearanceSettings Appearance,
    PlaybackSettings Playback) : HostMessage;
