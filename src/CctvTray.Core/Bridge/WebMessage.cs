using System.Text.Json.Serialization;

namespace CctvTray.Core.Bridge;

/// <summary>
/// Nachricht der Web-Oberfläche an den Host (<c>contracts/webview-bridge.md</c> › Web → Host).
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ReadyMessage), "ready")]
[JsonDerivedType(typeof(TileStateMessage), "tile.state")]
[JsonDerivedType(typeof(SnapshotMessage), "snapshot")]
[JsonDerivedType(typeof(PinToggleMessage), "pin.toggle")]
[JsonDerivedType(typeof(SettingsOpenMessage), "settings.open")]
[JsonDerivedType(typeof(CamerasManageMessage), "cameras.manage")]
[JsonDerivedType(typeof(FlyoutCloseMessage), "flyout.close")]
[JsonDerivedType(typeof(LogMessage), "log")]
[JsonDerivedType(typeof(UserInteractionMessage), "user.interaction")]
public abstract record WebMessage
{
    /// <summary>Protokollversion, immer <see cref="BridgeProtocol.Version"/>.</summary>
    [JsonPropertyOrder(-1)]
    public int V { get; init; } = BridgeProtocol.Version;
}
