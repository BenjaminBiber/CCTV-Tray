using System.Text.Json;
using System.Text.Json.Serialization;

namespace CctvTray.Core.Settings;

/// <summary>Source-generierter JSON-Kontext für <see cref="AppSettings"/> (camelCase, Enums als camelCase-Strings).</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    WriteIndented = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(AppSettings))]
public sealed partial class SettingsJsonContext : JsonSerializerContext;
