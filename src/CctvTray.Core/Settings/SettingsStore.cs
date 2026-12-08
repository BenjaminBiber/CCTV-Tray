using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CctvTray.Core.Settings;

/// <summary>
/// Lädt, prüft und speichert <c>settings.json</c> atomar (research.md › R9, FR-035).
/// Eine ungültige Datei wird nie überschrieben; solange sie ungültig ist, ist <see cref="Save"/> gesperrt.
/// </summary>
public sealed class SettingsStore
{
    /// <summary>Name der Umgebungsvariable, die den Basisordner überschreibt.</summary>
    public const string HomeVariable = "CCTVTRAY_HOME";

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // Ohne gelockerten Encoder würde „+“ im Hotkey als + geschrieben; die Datei soll von Hand lesbar bleiben.
    private static readonly JsonSerializerOptions WriteOptions = new(SettingsJsonContext.Default.Options)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Lock _gate = new();

    /// <summary>Erzeugt einen Store für die angegebene Datei.</summary>
    /// <param name="filePath">Pfad der <c>settings.json</c>.</param>
    public SettingsStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = Path.GetFullPath(filePath);
    }

    /// <summary>Erzeugt einen Store für <c>settings.json</c> im Basisordner aus <see cref="ResolveHome"/>.</summary>
    public SettingsStore()
        : this(Path.Combine(ResolveHome(), "settings.json"))
    {
    }

    /// <summary>Wird nach <see cref="Load"/> und <see cref="Save"/> ausgelöst.</summary>
    public event EventHandler? Changed;

    /// <summary>Pfad der Konfigurationsdatei.</summary>
    public string FilePath { get; }

    /// <summary>Pfad der Sicherungskopie.</summary>
    public string BackupPath => FilePath + ".bak";

    /// <summary>Zuletzt gültige Konfiguration.</summary>
    public AppSettings Current { get; private set; } = new();

    /// <summary><c>true</c>, solange die Datei auf der Platte ungültig ist.</summary>
    public bool IsFileInvalid { get; private set; }

    /// <summary>Fehlertext zur ungültigen Datei, sonst <c>null</c>.</summary>
    public string? LastError { get; private set; }

    /// <summary>Basisordner: <c>CCTVTRAY_HOME</c>, falls gesetzt, sonst <c>%AppData%\CCTV Tray</c>.</summary>
    /// <returns>Absoluter Ordnerpfad.</returns>
    public static string ResolveHome()
    {
        var home = Environment.GetEnvironmentVariable(HomeVariable);
        return string.IsNullOrWhiteSpace(home)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CCTV Tray")
            : Path.GetFullPath(home);
    }

    /// <summary>Lädt die Datei. Fehlt sie, gelten Standardwerte; ist sie ungültig, bleibt sie unverändert.</summary>
    /// <returns>Die nun gültige Konfiguration.</returns>
    public AppSettings Load()
    {
        lock (_gate)
        {
            if (!File.Exists(FilePath))
            {
                Current = new AppSettings();
                IsFileInvalid = false;
                LastError = null;
            }
            else if (TryRead(FilePath, out var settings, out var error))
            {
                Current = settings;
                IsFileInvalid = false;
                LastError = null;
            }
            else
            {
                IsFileInvalid = true;
                LastError = $"Die Konfigurationsdatei „{FilePath}“ ist ungültig: {error}";
                Current = File.Exists(BackupPath) && TryRead(BackupPath, out var backup, out _) ? backup : new AppSettings();
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return Current;
    }

    /// <summary>Speichert atomar (<c>.tmp</c> + <c>File.Replace</c> mit <c>.bak</c>).</summary>
    /// <param name="settings">Zu speichernde Konfiguration.</param>
    /// <exception cref="InvalidOperationException">Die Datei auf der Platte ist ungültig.</exception>
    /// <exception cref="ArgumentException">Die Konfiguration verletzt Regeln.</exception>
    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var errors = SettingsValidator.Validate(settings);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(Environment.NewLine, errors), nameof(settings));
        }

        lock (_gate)
        {
            if (IsFileInvalid)
            {
                throw new InvalidOperationException(
                    "Die Konfigurationsdatei ist ungültig und wird nicht überschrieben. Bitte zuerst die Datei korrigieren.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(settings, WriteOptions.GetTypeInfo(typeof(AppSettings))));
            if (File.Exists(FilePath))
            {
                File.Replace(tmp, FilePath, BackupPath);
            }
            else
            {
                File.Move(tmp, FilePath);
            }

            Current = settings;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static bool TryRead(string path, out AppSettings settings, out string error)
    {
        settings = new AppSettings();
        try
        {
            if (JsonNode.Parse(File.ReadAllText(path), documentOptions: DocumentOptions) is not JsonObject root)
            {
                error = "Das Wurzelelement ist kein JSON-Objekt.";
                return false;
            }

            root = SettingsMigrations.Migrate(root);
            var parsed = root.Deserialize(SettingsJsonContext.Default.AppSettings);
            if (parsed is null)
            {
                error = "Die Datei ist leer.";
                return false;
            }

            var errors = SettingsValidator.Validate(parsed);
            if (errors.Count > 0)
            {
                error = string.Join(" ", errors);
                return false;
            }

            settings = parsed;
            error = "";
            return true;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
            return false;
        }
    }
}
