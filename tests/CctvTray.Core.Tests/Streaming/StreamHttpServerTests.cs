using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using CctvTray.Core.Streaming;
using Microsoft.Extensions.Time.Testing;

namespace CctvTray.Core.Tests.Streaming;

public sealed class StreamHttpServerTests : IAsyncLifetime
{
    private const string Playlist = "#EXTM3U\n#EXT-X-TARGETDURATION:2\n#EXTINF:2.0,\nseg_00001.ts\n";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cctv-stream-" + Guid.NewGuid().ToString("N"));
    private readonly string _token = StreamToken.Create();
    private readonly FakeTimeProvider _time = new();
    private readonly CapturingLogger<StreamHttpServer> _logger = new();
    private readonly HttpClient _http = new();
    private ViewerTracker _viewers = null!;
    private StreamHttpServer _server = null!;

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(Path.Combine(_dir, "index.m3u8"), Playlist);
        await File.WriteAllBytesAsync(Path.Combine(_dir, "seg_00001.ts"), [0x47, 1, 2, 3]);
        await File.WriteAllTextAsync(Path.Combine(_dir, "secret.txt"), "geheim");

        _viewers = new ViewerTracker(_time);
        _server = new StreamHttpServer(new StreamHttpServerOptions(_dir, _token, 0, [IPAddress.Loopback]), _viewers, _logger);
        await _server.StartAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
        _http.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private string Url(string path) => $"http://127.0.0.1:{_server.Port}{path}";

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path) =>
        _http.SendAsync(new HttpRequestMessage(method, Url(path)), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Playlist_WithToken_Returns200()
    {
        using var response = await SendAsync(HttpMethod.Get, $"/live/{_token}/index.m3u8");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.apple.mpegurl", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoCache);
        Assert.Empty(response.Headers.Server);
        Assert.Equal(Playlist, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, _viewers.Count);
    }

    [Fact]
    public async Task ChangeToken_OldTokenReturns404_NewTokenReturns200()
    {
        var newToken = StreamToken.Create();

        _server.ChangeToken(newToken);

        using var old = await SendAsync(HttpMethod.Get, $"/live/{_token}/index.m3u8");
        using var current = await SendAsync(HttpMethod.Get, $"/live/{newToken}/index.m3u8");
        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
    }

    [Fact]
    public async Task Segment_WithToken_Returns200()
    {
        using var response = await SendAsync(HttpMethod.Get, $"/live/{_token}/seg_00001.ts");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("video/mp2t", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal([0x47, 1, 2, 3], await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Head_ReturnsHeadersWithoutBody()
    {
        using var response = await SendAsync(HttpMethod.Head, $"/live/{_token}/seg_00001.ts");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("video/mp2t", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(4, response.Content.Headers.ContentLength);
    }

    [Theory]
    [InlineData("/live/WRONGTOKENWRONGTOKEN12/index.m3u8")]
    [InlineData("/live//index.m3u8")]
    [InlineData("/live/index.m3u8")]
    [InlineData("/index.m3u8")]
    [InlineData("/")]
    public async Task WrongOrMissingToken_Returns404(string path)
    {
        using var response = await SendAsync(HttpMethod.Get, path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("seg_abc.ts")]
    [InlineData("seg_1.ts")]
    [InlineData("secret.txt")]
    [InlineData("seg_00002.ts")]
    [InlineData("..%2Fsecret.txt")]
    [InlineData("..%5Csecret.txt")]
    public async Task OtherFiles_Return404(string file)
    {
        using var response = await SendAsync(HttpMethod.Get, $"/live/{_token}/{file}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DotSegments_Return404()
    {
        // Rohpfad über TcpClient, weil HttpClient ../ selbst auflöst.
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, _server.Port, TestContext.Current.CancellationToken);
        await using var stream = tcp.GetStream();
        await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(
            $"GET /live/{_token}/../{_token}/secret.txt HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n"), TestContext.Current.CancellationToken);
        using var reader = new StreamReader(stream);
        var statusLine = await reader.ReadLineAsync(TestContext.Current.CancellationToken);

        Assert.StartsWith("HTTP/1.1 404", statusLine);
    }

    [Fact]
    public async Task Post_Returns405()
    {
        using var response = await SendAsync(HttpMethod.Post, $"/live/{_token}/index.m3u8");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task Stop_ReleasesPortWithin3Seconds()
    {
        var port = _server.Port;
        var watch = Stopwatch.StartNew();
        await _server.StopAsync(TestContext.Current.CancellationToken);

        using var listener = new TcpListener(IPAddress.Loopback, port);
        while (true)
        {
            try
            {
                listener.Start();
                break;
            }
            catch (SocketException) when (watch.Elapsed < TimeSpan.FromSeconds(3))
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
            }
        }

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3));
        listener.Stop();
    }

    [Fact]
    public async Task Log_NeverContainsToken()
    {
        (await SendAsync(HttpMethod.Get, $"/live/{_token}/index.m3u8")).Dispose();
        (await SendAsync(HttpMethod.Get, $"/live/{_token}/secret.txt")).Dispose();
        (await SendAsync(HttpMethod.Post, $"/live/{_token}/index.m3u8")).Dispose();
        await _server.StopAsync(TestContext.Current.CancellationToken);

        Assert.NotEmpty(_logger.Messages);
        Assert.Contains(_logger.Messages, m => m.Contains("/live/***", StringComparison.Ordinal));
        Assert.DoesNotContain(_logger.Messages, m => m.Contains(_token, StringComparison.Ordinal));
    }

    [Fact]
    public void MaskPath_ReplacesTokenSegment()
    {
        Assert.Equal("/live/***/index.m3u8", StreamHttpServer.MaskPath("/live/abc/index.m3u8"));
        Assert.Equal("/other", StreamHttpServer.MaskPath("/other"));
    }
}
