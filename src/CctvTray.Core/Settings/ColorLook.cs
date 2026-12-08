using System.Text.Json.Serialization;

namespace CctvTray.Core.Settings;

/// <summary>Farblook des Monitors.</summary>
public enum ColorLook
{
    /// <summary>Originalfarben.</summary>
    [JsonStringEnumMemberName("original")]
    Original,

    /// <summary>Schwarzweiß.</summary>
    [JsonStringEnumMemberName("blackWhite")]
    BlackWhite,

    /// <summary>Grüner Phosphor.</summary>
    [JsonStringEnumMemberName("phosphorGreen")]
    PhosphorGreen,
}
