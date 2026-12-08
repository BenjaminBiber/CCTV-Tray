using System.Text.Json.Serialization;

namespace CctvTray.Core.Bridge;

/// <summary>Source-generierter JSON-Kontext für die Bridge-Nachrichten (camelCase, Enums als Strings).</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    AllowOutOfOrderMetadataProperties = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(HostMessage))]
[JsonSerializable(typeof(WebMessage))]
public sealed partial class BridgeJsonContext : JsonSerializerContext;
