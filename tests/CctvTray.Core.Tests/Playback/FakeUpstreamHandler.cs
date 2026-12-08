namespace CctvTray.Core.Tests.Playback;

/// <summary>Upstream-Ersatz für <see cref="CctvTray.Core.Playback.StreamProxy"/>-Tests.</summary>
internal sealed class FakeUpstreamHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return respond(request, cancellationToken);
    }
}
