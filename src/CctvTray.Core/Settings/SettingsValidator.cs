using CctvTray.Core.Discovery;
using CctvTray.Core.Input;

namespace CctvTray.Core.Settings;

/// <summary>Prüft <see cref="AppSettings"/> gegen die Regeln aus data-model.md und liefert deutsche Fehlermeldungen.</summary>
public static class SettingsValidator
{
    /// <summary>Höchstzahl konfigurierter Kameras.</summary>
    public const int MaxCameras = 32;

    /// <summary>Prüft die Konfiguration.</summary>
    /// <param name="settings">Zu prüfende Konfiguration.</param>
    /// <returns>Fehlermeldungen; leer, wenn gültig.</returns>
    public static IReadOnlyList<string> Validate(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var errors = new List<string>();

        if (settings.SchemaVersion != AppSettings.CurrentSchemaVersion)
        {
            errors.Add($"Unbekannte schemaVersion {settings.SchemaVersion} (unterstützt: {AppSettings.CurrentSchemaVersion}).");
        }

        ValidateCameras(settings.Cameras ?? [], errors);

        if (settings.Flyout is null)
        {
            errors.Add("„flyout“ fehlt.");
        }
        else if (double.IsNaN(settings.Flyout.WidthDip) || settings.Flyout.WidthDip < 320)
        {
            errors.Add($"Flyout-Breite {settings.Flyout.WidthDip} ist kleiner als 320.");
        }

        if (settings.Appearance is null)
        {
            errors.Add("„appearance“ fehlt.");
        }

        if (settings.Playback is null)
        {
            errors.Add("„playback“ fehlt.");
        }
        else
        {
            CheckRange(errors, "graceSeconds", settings.Playback.GraceSeconds, 0, 600);
            CheckRange(errors, "retrySeconds", settings.Playback.RetrySeconds, 5, 300);
            CheckRange(errors, "stallSeconds", settings.Playback.StallSeconds, 5, 60);
            CheckRange(errors, "sequencerSeconds", settings.Playback.SequencerSeconds, 3, 120);
        }

        if (settings.Stream is null)
        {
            errors.Add("„stream“ fehlt.");
        }
        else
        {
            ValidateStream(settings.Stream, errors);
        }

        if (!HotkeyParser.TryParse(settings.Hotkey, out _))
        {
            errors.Add($"Hotkey „{settings.Hotkey}“ ist ungültig (Beispiel: Ctrl+Alt+K; leer = aus).");
        }

        if (settings.SnapshotFolder is not null && !Path.IsPathFullyQualified(settings.SnapshotFolder))
        {
            errors.Add($"Snapshot-Ordner „{settings.SnapshotFolder}“ ist kein absoluter Pfad.");
        }

        return errors;
    }

    private static void ValidateCameras(IReadOnlyList<Camera> cameras, List<string> errors)
    {
        if (cameras.Count > MaxCameras)
        {
            errors.Add($"Es sind {cameras.Count} Kameras konfiguriert, erlaubt sind höchstens {MaxCameras}.");
        }

        var ids = new HashSet<Guid>();
        var urls = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < cameras.Count; i++)
        {
            var camera = cameras[i];
            var label = $"Kamera {i + 1}";
            if (camera is null)
            {
                errors.Add($"{label}: Eintrag fehlt.");
                continue;
            }

            if (camera.Id == Guid.Empty)
            {
                errors.Add($"{label}: ID fehlt.");
            }
            else if (!ids.Add(camera.Id))
            {
                errors.Add($"{label}: ID {camera.Id} ist doppelt.");
            }

            var name = camera.Name?.Trim() ?? "";
            if (name.Length is < 1 or > 40)
            {
                errors.Add($"{label}: Name muss 1–40 Zeichen lang sein.");
            }

            if (!TryHttpUri(camera.StreamUrl, out var streamUri))
            {
                errors.Add($"{label}: Stream-URL „{camera.StreamUrl}“ ist keine absolute http/https-URL.");
            }
            else if (!urls.Add(UrlNormalizer.Normalize(streamUri)))
            {
                errors.Add($"{label}: Stream-URL „{camera.StreamUrl}“ ist bereits konfiguriert.");
            }

            if (camera.SourcePageUrl is not null && !TryHttpUri(camera.SourcePageUrl, out _))
            {
                errors.Add($"{label}: Quellseite „{camera.SourcePageUrl}“ ist keine absolute http/https-URL.");
            }
        }
    }

    private static void ValidateStream(StreamSettings stream, List<string> errors)
    {
        if (!Enum.IsDefined(stream.Quality))
        {
            errors.Add($"Stream-Qualität „{stream.Quality}“ ist ungültig (480p, 720p oder 1080p).");
        }

        CheckRange(errors, "stream.port", stream.Port, 1024, 65535);

        if (stream.VideoDevice is not null && string.IsNullOrWhiteSpace(stream.VideoDevice))
        {
            errors.Add("Stream-Webcam ist leer (null = nicht gewählt).");
        }

        if (stream.AudioDevice is not null && string.IsNullOrWhiteSpace(stream.AudioDevice))
        {
            errors.Add("Stream-Mikrofon ist leer (null = kein Ton).");
        }

        if (stream.Token is not null &&
            (stream.Token.Length < 22 || !stream.Token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
        {
            errors.Add("Stream-Token muss Base64url ohne Padding mit mindestens 22 Zeichen sein.");
        }

        if (stream.BindAddress is not null &&
            (!System.Net.IPAddress.TryParse(stream.BindAddress, out var address) ||
             address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
             stream.BindAddress.Count(c => c == '.') != 3))
        {
            errors.Add($"Bind-Adresse „{stream.BindAddress}“ ist keine IPv4-Adresse.");
        }
    }

    private static bool TryHttpUri(string? value, out Uri uri)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var parsed) &&
            (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps))
        {
            uri = parsed;
            return true;
        }

        uri = null!;
        return false;
    }

    private static void CheckRange(List<string> errors, string name, int value, int min, int max)
    {
        if (value < min || value > max)
        {
            errors.Add($"„{name}“ = {value} liegt außerhalb von {min}–{max}.");
        }
    }
}
