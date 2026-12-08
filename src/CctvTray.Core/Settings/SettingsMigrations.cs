using System.Text.Json.Nodes;

namespace CctvTray.Core.Settings;

/// <summary>Migrationskette <c>Migrate_n_to_n+1</c> für ältere <c>schemaVersion</c>en (research.md › R9).</summary>
public static class SettingsMigrations
{
    private static readonly Dictionary<int, Func<JsonObject, JsonObject>> Steps = new();

    /// <summary>Hebt das JSON-Dokument auf <see cref="AppSettings.CurrentSchemaVersion"/>.</summary>
    /// <param name="root">Wurzelobjekt der Datei.</param>
    /// <returns>Migriertes Wurzelobjekt.</returns>
    /// <exception cref="InvalidDataException">Version fehlt, ist unbekannt oder höher als unterstützt.</exception>
    public static JsonObject Migrate(JsonObject root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var version = ReadVersion(root);
        if (version > AppSettings.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"schemaVersion {version} ist neuer als die unterstützte Version {AppSettings.CurrentSchemaVersion}.");
        }

        while (version < AppSettings.CurrentSchemaVersion)
        {
            if (!Steps.TryGetValue(version, out var step))
            {
                throw new InvalidDataException($"Für schemaVersion {version} gibt es keine Migration.");
            }

            root = step(root);
            version++;
            root["schemaVersion"] = version;
        }

        return root;
    }

    private static int ReadVersion(JsonObject root)
    {
        if (root["schemaVersion"] is JsonValue value && value.TryGetValue<int>(out var version) && version >= 1)
        {
            return version;
        }

        throw new InvalidDataException("„schemaVersion“ fehlt oder ist keine ganze Zahl ≥ 1.");
    }
}
