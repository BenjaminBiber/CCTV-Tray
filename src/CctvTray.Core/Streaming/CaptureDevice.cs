namespace CctvTray.Core.Streaming;

/// <summary>Ein Aufnahmegerät, wie es <c>ffmpeg -list_devices true -f dshow</c> meldet.</summary>
/// <param name="Name">Anzeigename, mit dem ffmpeg das Gerät öffnet (z. B. <c>video=Name</c>).</param>
/// <param name="Kind">Video oder Audio.</param>
/// <param name="AlternativeName">Eindeutiger Gerätepfad („Alternative name“), falls gemeldet.</param>
public sealed record CaptureDevice(string Name, CaptureDeviceKind Kind, string? AlternativeName = null);
