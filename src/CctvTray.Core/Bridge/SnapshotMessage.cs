namespace CctvTray.Core.Bridge;

/// <summary>Web → Host <c>snapshot</c>: unverändertes Videobild als PNG.</summary>
/// <param name="Channel">Kanalnummer.</param>
/// <param name="CameraId">ID der Kamera.</param>
/// <param name="PngBase64">PNG-Daten in Base64.</param>
/// <param name="Width">Breite in Pixeln (<c>videoWidth</c>).</param>
/// <param name="Height">Höhe in Pixeln (<c>videoHeight</c>).</param>
public sealed record SnapshotMessage(int Channel, Guid CameraId, string PngBase64, int Width, int Height) : WebMessage;
