namespace CctvTray.Core.Bridge;

/// <summary>Host → Web <c>streams.stop</c>: alle Streams beenden, Kacheln werden <c>idle</c>.</summary>
public sealed record StreamsStopMessage : HostMessage;
