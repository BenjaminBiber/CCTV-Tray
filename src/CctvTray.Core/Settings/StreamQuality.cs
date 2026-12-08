using System.Text.Json.Serialization;

namespace CctvTray.Core.Settings;

/// <summary>Auflösung des eigenen Streams (specs/002-eigener-stream › FR-102), jeweils 15 fps.</summary>
public enum StreamQuality
{
    /// <summary>854×480.</summary>
    [JsonStringEnumMemberName("480p")]
    P480,

    /// <summary>1280×720 (Standard).</summary>
    [JsonStringEnumMemberName("720p")]
    P720,

    /// <summary>1920×1080.</summary>
    [JsonStringEnumMemberName("1080p")]
    P1080,
}
