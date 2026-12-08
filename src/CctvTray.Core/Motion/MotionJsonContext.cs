using System.Text.Json.Serialization;

namespace CctvTray.Core.Motion;

/// <summary>Source-generierter JSON-Kontext für Zeilen in <c>events.jsonl</c> (camelCase, einzeilig, ohne <c>null</c>-Felder).</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = false)]
[JsonSerializable(typeof(MotionEvent))]
public sealed partial class MotionJsonContext : JsonSerializerContext;
