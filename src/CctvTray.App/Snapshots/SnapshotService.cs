using System.IO;
using CctvTray.Core.Bridge;
using CctvTray.Core.Settings;
using CctvTray.Core.Snapshots;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Snapshots;

/// <summary>
/// Schreibt Snapshots der Web-Oberfläche als PNG in den Snapshot-Ordner (research.md › R11, FR-041).
/// </summary>
public sealed class SnapshotService
{
    /// <summary>Höchstgröße eines Snapshots nach dem Dekodieren.</summary>
    public const int MaxBytes = 20 * 1024 * 1024;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly SettingsStore _settings;
    private readonly ILogger<SnapshotService> _logger;

    /// <summary>
    /// Erzeugt den Dienst.
    /// </summary>
    /// <param name="settings">Konfiguration mit dem Snapshot-Ordner.</param>
    /// <param name="logger">Logger.</param>
    public SnapshotService(SettingsStore settings, ILogger<SnapshotService> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    /// <summary>Zielordner: <c>snapshotFolder</c> aus den Einstellungen oder <c>Bilder\CCTV Tray</c>.</summary>
    public string Folder => _settings.Current.SnapshotFolder is { Length: > 0 } folder
        ? folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "CCTV Tray");

    /// <summary>
    /// Prüft und schreibt einen Snapshot.
    /// </summary>
    /// <param name="message">Nachricht <c>snapshot</c> der Web-Oberfläche.</param>
    /// <param name="cameraName">Anzeigename der Kamera für den Dateinamen.</param>
    /// <returns><see cref="SnapshotSavedMessage"/> oder <see cref="SnapshotFailedMessage"/>.</returns>
    public async Task<HostMessage> SaveAsync(SnapshotMessage message, string cameraName)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.PngBase64.Length > (MaxBytes + 2) / 3 * 4)
        {
            return Fail(message, "too large");
        }

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(message.PngBase64);
        }
        catch (FormatException)
        {
            return Fail(message, "invalid data");
        }

        if (bytes.Length > MaxBytes || !bytes.AsSpan().StartsWith(PngSignature))
        {
            return Fail(message, bytes.Length > MaxBytes ? "too large" : "invalid data");
        }

        try
        {
            var folder = Folder;
            Directory.CreateDirectory(folder);
            var name = SnapshotFileName.Create(cameraName, DateTime.Now, candidate => File.Exists(Path.Combine(folder, candidate)));
            var path = Path.Combine(folder, name);
            await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await stream.WriteAsync(bytes);
            }

            _logger.LogInformation(
                "Snapshot gespeichert: {Path} ({Width}×{Height}, {Bytes} Bytes)", path, message.Width, message.Height, bytes.Length);
            return new SnapshotSavedMessage(message.Channel, name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            _logger.LogWarning(ex, "Snapshot von Kanal {Channel} konnte nicht geschrieben werden", message.Channel);
            return new SnapshotFailedMessage(message.Channel, "write failed");
        }
    }

    private SnapshotFailedMessage Fail(SnapshotMessage message, string reason)
    {
        _logger.LogWarning("Snapshot von Kanal {Channel} verworfen: {Reason}", message.Channel, reason);
        return new SnapshotFailedMessage(message.Channel, reason);
    }
}
