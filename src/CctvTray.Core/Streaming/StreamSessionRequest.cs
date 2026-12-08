using System.Net;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Streaming;

/// <summary>Alles, was <see cref="StreamSession.StartAsync"/> für eine Sendung braucht.</summary>
/// <param name="Encoder">Gewählter H.264-Encoder.</param>
/// <param name="Quality">Qualitätsstufe.</param>
/// <param name="Token">Token im Pfad <c>/live/&lt;token&gt;/</c>.</param>
/// <param name="Port">HTTP-Port (0 = beliebig, nur für Tests).</param>
/// <param name="BindAddresses">Adressen, an die der Server bindet.</param>
/// <param name="WorkRoot">Elternordner der Arbeitsordner; jede Sitzung bekommt darin einen eigenen GUID-Ordner.</param>
public sealed record StreamSessionRequest(
    string Encoder,
    StreamQuality Quality,
    string Token,
    int Port,
    IReadOnlyList<IPAddress> BindAddresses,
    string WorkRoot)
{
    /// <summary>DirectShow-Name der Webcam.</summary>
    public string? VideoDevice { get; init; }

    /// <summary>DirectShow-Name des Mikrofons; <c>null</c> = ohne Ton.</summary>
    public string? AudioDevice { get; init; }

    /// <summary>Testbild statt Webcam.</summary>
    public bool TestSource { get; init; }
}
