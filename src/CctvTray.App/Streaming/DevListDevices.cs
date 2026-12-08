#if DEBUG
using System.Windows;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Streaming;

/// <summary>
/// Debug-Prüfung <c>--dev-list-devices</c>: schreibt die DirectShow-Geräte ins Log und beendet die App
/// (Exit-Code 0 = mindestens ein Gerät, 1 = keine Geräte oder ffmpeg fehlt).
/// </summary>
public sealed class DevListDevices
{
    /// <summary>Kommandozeilenargument, das die Prüfung startet.</summary>
    public const string Argument = "--dev-list-devices";

    private readonly DeviceCatalog _catalog;
    private readonly ILogger<DevListDevices> _logger;

    /// <summary>Erzeugt die Prüfung.</summary>
    /// <param name="catalog">Gerätekatalog.</param>
    /// <param name="logger">Logger.</param>
    public DevListDevices(DeviceCatalog catalog, ILogger<DevListDevices> logger)
    {
        _catalog = catalog;
        _logger = logger;
    }

    /// <summary>Listet die Geräte und beendet danach die Anwendung.</summary>
    /// <param name="app">Die laufende Anwendung.</param>
    public async Task RunAsync(Application app)
    {
        var devices = await _catalog.ListAsync();
        foreach (var device in devices)
        {
            _logger.LogInformation("list-devices: {Kind} „{Name}“ ({Alternative})", device.Kind, device.Name, device.AlternativeName);
        }

        _logger.LogInformation("list-devices: beendet, {Count} Geräte", devices.Count);
        app.Shutdown(devices.Count > 0 ? 0 : 1);
    }
}
#endif
