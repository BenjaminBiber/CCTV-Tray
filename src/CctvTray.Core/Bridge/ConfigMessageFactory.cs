using CctvTray.Core.Settings;

namespace CctvTray.Core.Bridge;

/// <summary>
/// Baut die <see cref="ConfigMessage"/> aus der Konfiguration: nur aktivierte Kameras, Kanal =
/// Position unter den aktivierten in Listenreihenfolge (data-model.md › Camera).
/// </summary>
public static class ConfigMessageFactory
{
    /// <summary>
    /// Erzeugt die Nachricht.
    /// </summary>
    /// <param name="settings">Die gültige Konfiguration.</param>
    /// <returns>Die <c>config</c>-Nachricht für die Web-Oberfläche.</returns>
    public static ConfigMessage Create(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var cameras = settings.Cameras
            .Where(camera => camera.Enabled)
            .Select((camera, index) => new BridgeCamera(index + 1, camera.Id, camera.Name, camera.StreamUrl))
            .ToList();
        return new ConfigMessage(cameras, settings.Appearance, settings.Playback);
    }
}
