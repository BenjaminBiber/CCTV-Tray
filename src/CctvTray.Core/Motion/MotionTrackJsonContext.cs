using System.Text.Json.Serialization;

namespace CctvTray.Core.Motion;

/// <summary>Source-generierter JSON-Kontext für Spur-Dateien <c>….track.json</c> (camelCase, einzeilig).</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = false)]
[JsonSerializable(typeof(MotionTrackFile))]
public sealed partial class MotionTrackJsonContext : JsonSerializerContext;
