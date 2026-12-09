using System.Text.Json.Serialization;

namespace CctvTray.Core.Bridge;

/// <summary>
/// Nachricht vom Host an die Web-Oberfläche (<c>contracts/webview-bridge.md</c> › Host → Web).
/// Serialisiert als flaches JSON-Objekt mit <c>type</c> und <c>v</c>.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ConfigMessage), "config")]
[JsonDerivedType(typeof(StreamsStartMessage), "streams.start")]
[JsonDerivedType(typeof(StreamsStopMessage), "streams.stop")]
[JsonDerivedType(typeof(VisibilityMessage), "visibility")]
[JsonDerivedType(typeof(NetworkResumeMessage), "network.resume")]
[JsonDerivedType(typeof(PinStateMessage), "pin.state")]
[JsonDerivedType(typeof(ViewToggleMessage), "view.toggle")]
[JsonDerivedType(typeof(SnapshotSavedMessage), "snapshot.saved")]
[JsonDerivedType(typeof(SnapshotFailedMessage), "snapshot.failed")]
[JsonDerivedType(typeof(MotionStateMessage), "motion.state")]
[JsonDerivedType(typeof(MotionViewMessage), "motion.view")]
public abstract record HostMessage
{
    /// <summary>Protokollversion, immer <see cref="BridgeProtocol.Version"/>.</summary>
    [JsonPropertyOrder(-1)]
    public int V { get; init; } = BridgeProtocol.Version;
}
