using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CctvTray.Core.Motion;
using CctvTray.Core.Playback;
using Microsoft.Extensions.Time.Testing;

namespace CctvTray.Core.Tests.Playback;

public class StreamProxyTests
{
    private static readonly Uri Cam1 = new("https://hofkamera.weidezaun.net/hls/cam1/index.m3u8");
    private static readonly Dictionary<string, string> NoHeaders = new();

    [Fact]
    public async Task HostOutsideWhitelistGets403WithoutUpstreamRequest()
    {
        var (proxy, handler) = Create(_ => Ok("#EXTM3U"));

        var response = await proxy.SendAsync("GET", ProxyUrl.ToProxy(new Uri("https://example.com/a.m3u8")), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(403, response.StatusCode);
        Assert.Null(response.Content);
        Assert.Equal("host", response.Error);
        Assert.Contains(response.Headers, h => h.Key == StreamProxy.ErrorHeader && h.Value == "host");
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task OtherMethodsGet405(string method)
    {
        var (proxy, handler) = Create(_ => Ok("x"));

        var response = await proxy.SendAsync(method, ProxyUrl.ToProxy(Cam1), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(405, response.StatusCode);
        Assert.Contains(response.Headers, h => h.Key == "Allow" && h.Value == "GET, HEAD");
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task MalformedProxyAddressGets400()
    {
        var (proxy, _) = Create(_ => Ok("x"));

        var response = await proxy.SendAsync("GET", new Uri("https://proxy.cctv.invalid/ftp/example.com/a"), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(400, response.StatusCode);
    }

    [Fact]
    public async Task PreflightAllowsTheAppOrigin()
    {
        var (proxy, handler) = Create(_ => Ok("x"));

        var response = await proxy.SendAsync("OPTIONS", ProxyUrl.ToProxy(Cam1), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(204, response.StatusCode);
        Assert.Contains(response.Headers, h => h.Key == "Access-Control-Allow-Origin" && h.Value == "https://app.cctv.invalid");
        Assert.Contains(response.Headers, h => h.Key == "Access-Control-Allow-Headers" && h.Value == "Range");
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task SuccessfulResponseIsPassedThroughWithAllowedHeadersOnly()
    {
        var (proxy, handler) = Create(_ =>
        {
            var response = Ok("#EXTM3U\n", "application/vnd.apple.mpegurl");
            response.Headers.Add("Set-Cookie", "hlsSession=abc");
            response.Headers.Add("Server", "nginx");
            response.Headers.AcceptRanges.Add("bytes");
            response.Headers.CacheControl = new CacheControlHeaderValue { MaxAge = TimeSpan.FromHours(1) };
            return response;
        });

        var response = await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(200, response.StatusCode);
        Assert.Equal(Cam1, response.Original);
        Assert.Null(response.Error);
        Assert.Equal(
            ["Content-Type", "Content-Length", "Accept-Ranges", "Cache-Control", "Access-Control-Allow-Origin", "Access-Control-Expose-Headers"],
            response.Headers.Select(h => h.Key));
        Assert.Contains(new KeyValuePair<string, string>("Cache-Control", "no-store"), response.Headers);
        Assert.Contains(new KeyValuePair<string, string>("Content-Type", "application/vnd.apple.mpegurl"), response.Headers);
        Assert.Contains(new KeyValuePair<string, string>("Content-Length", "8"), response.Headers);
        Assert.NotNull(response.Content);
        Assert.Equal("#EXTM3U\n", await new StreamReader(response.Content).ReadToEndAsync(TestContext.Current.CancellationToken));
        Assert.Single(handler.Requests);
        Assert.Equal(Cam1, handler.Requests[0].RequestUri);
    }

    [Fact]
    public async Task HeadersTextUsesCrLf()
    {
        var (proxy, _) = Create(_ => Ok("x", "text/plain"));

        var response = await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), NoHeaders, TestContext.Current.CancellationToken);

        Assert.StartsWith("Content-Type: text/plain\r\nContent-Length: 1\r\nCache-Control: no-store", response.HeadersText);
    }

    [Fact]
    public async Task OnlyUserAgentAcceptAndRangeAreForwarded()
    {
        var (proxy, handler) = Create(_ => Ok("x"));
        var headers = new Dictionary<string, string>
        {
            ["user-agent"] = "Mozilla/5.0 Edg/140",
            ["Accept"] = "*/*",
            ["Range"] = "bytes=0-99",
            ["Cookie"] = "webview=1",
            ["Referer"] = "https://app.cctv.invalid/monitor.html",
            ["Origin"] = "https://app.cctv.invalid",
        };

        await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), headers, TestContext.Current.CancellationToken);

        var sent = handler.Requests[0].Headers;
        Assert.Equal("Mozilla/5.0 Edg/140", sent.UserAgent.ToString());
        Assert.Equal("*/*", sent.Accept.ToString());
        Assert.Equal("bytes=0-99", sent.Range!.ToString());
        Assert.False(sent.Contains("Cookie"));
        Assert.False(sent.Contains("Referer"));
        Assert.False(sent.Contains("Origin"));
    }

    [Fact]
    public async Task HeadHasNoBody()
    {
        var (proxy, handler) = Create(_ => Ok("abc"));

        var response = await proxy.SendAsync("HEAD", ProxyUrl.ToProxy(Cam1), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(200, response.StatusCode);
        Assert.Null(response.Content);
        Assert.Equal(HttpMethod.Head, handler.Requests[0].Method);
    }

    [Fact]
    public async Task UpstreamErrorStatusIsPassedThrough()
    {
        var (proxy, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("nope") });

        var response = await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(404, response.StatusCode);
        Assert.Null(response.Error);
    }

    [Fact]
    public async Task RedirectTargetHostIsAddedToWhitelist()
    {
        var cdn = new Uri("https://cdn.example.net:8443/hls/cam1/index.m3u8");
        var (proxy, _) = Create(request =>
        {
            var response = Ok("#EXTM3U");
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, cdn);
            return response;
        });
        Assert.False(proxy.Whitelist.IsAllowed(cdn));

        var response = await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(200, response.StatusCode);
        Assert.True(proxy.Whitelist.IsAllowed(cdn));
    }

    [Fact]
    public async Task RedirectThatWasNotFollowedGets502()
    {
        var (proxy, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.Found) { Content = new StringContent("") });

        var response = await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(502, response.StatusCode);
        Assert.Equal("redirects", response.Error);
    }

    [Fact]
    public async Task TimeoutGets502()
    {
        var handler = new FakeUpstreamHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Ok("never");
        });
        var proxy = new StreamProxy(Whitelist(Cam1), () => handler, TimeSpan.FromMilliseconds(100));

        var response = await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(502, response.StatusCode);
        Assert.Equal("timeout", response.Error);
        Assert.Contains(new KeyValuePair<string, string>(StreamProxy.ErrorHeader, "timeout"), response.Headers);
    }

    [Theory]
    [InlineData(HttpRequestError.NameResolutionError, "dns")]
    [InlineData(HttpRequestError.SecureConnectionError, "tls")]
    [InlineData(HttpRequestError.ConnectionError, "connect")]
    [InlineData(HttpRequestError.Unknown, "upstream")]
    public async Task NetworkErrorsGet502WithShortReason(HttpRequestError error, string reason)
    {
        var (proxy, _) = Create(_ => throw new HttpRequestException(error, "boom"));

        var response = await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(502, response.StatusCode);
        Assert.Equal(reason, response.Error);
    }

    [Fact]
    public async Task OneHandlerPerHostGroupAndNewHandlersAfterReset()
    {
        var cam2 = new Uri("http://192.168.1.20:8888/live/cam/index.m3u8");
        var created = 0;
        var proxy = new StreamProxy(Whitelist(Cam1, cam2), () =>
        {
            created++;
            return new FakeUpstreamHandler((_, _) => Task.FromResult(Ok("x")));
        }, StreamProxy.DefaultTimeout);
        var token = TestContext.Current.CancellationToken;

        await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), NoHeaders, token);
        await proxy.SendAsync("GET", ProxyUrl.ToProxy(new Uri(Cam1, "video1_stream.m3u8")), NoHeaders, token);
        await proxy.SendAsync("GET", ProxyUrl.ToProxy(cam2), NoHeaders, token);
        Assert.Equal(2, created);

        proxy.ResetSessions();
        await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), NoHeaders, token);
        Assert.Equal(3, created);
    }

    [Fact]
    public async Task CookieRedirectSessionIsKeptPerCameraAndDroppedOnReset()
    {
        using var server = CookieRedirectServer.Start();
        using var proxy = new StreamProxy(Whitelist(server.Playlist));
        var token = TestContext.Current.CancellationToken;

        var first = await proxy.SendAsync("GET", ProxyUrl.ToProxy(server.Playlist), NoHeaders, token);
        var firstBody = await new StreamReader(first.Content!).ReadToEndAsync(token);
        var second = await proxy.SendAsync("GET", ProxyUrl.ToProxy(server.Playlist), NoHeaders, token);
        await new StreamReader(second.Content!).ReadToEndAsync(token);

        Assert.Equal(200, first.StatusCode);
        Assert.StartsWith("#EXTM3U", firstBody);
        Assert.Equal(200, second.StatusCode);
        Assert.Equal(1, server.Redirects);
        Assert.True(server.SessionCookieSeen);

        proxy.ResetSessions();
        var third = await proxy.SendAsync("GET", ProxyUrl.ToProxy(server.Playlist), NoHeaders, token);
        await new StreamReader(third.Content!).ReadToEndAsync(token);

        Assert.Equal(200, third.StatusCode);
        Assert.Equal(2, server.Redirects);
    }

    [Fact]
    public async Task CachedSegmentIsServedWithoutUpstreamRequest()
    {
        var segment = new Uri("https://hofkamera.weidezaun.net/hls/cam1/seg_7.ts?sid=1");
        var (proxy, handler, cache) = CreateWithCache();
        cache.Put(segment, new byte[] { 1, 2, 3 }, "video/mp2t");
        var token = TestContext.Current.CancellationToken;

        var response = await proxy.SendAsync("GET", ProxyUrl.ToProxy(segment), NoHeaders, token);

        Assert.Equal(200, response.StatusCode);
        Assert.True(response.FromCache);
        Assert.Contains(response.Headers, h => h.Key == "Content-Type" && h.Value == "video/mp2t");
        Assert.Contains(response.Headers, h => h.Key == "Content-Length" && h.Value == "3");
        Assert.Contains(response.Headers, h => h.Key == "Access-Control-Allow-Origin" && h.Value == StreamProxy.AppOrigin);
        var body = new MemoryStream();
        await response.Content!.CopyToAsync(body, token);
        Assert.Equal(new byte[] { 1, 2, 3 }, body.ToArray());
        Assert.Empty(handler.Requests);
        Assert.Equal(1, proxy.CacheHits);
    }

    [Fact]
    public async Task PlaylistsRangeHeadAndBypassAreNeverServedFromCache()
    {
        var segment = new Uri("https://hofkamera.weidezaun.net/hls/cam1/seg_7.ts");
        var (proxy, handler, cache) = CreateWithCache();
        cache.Put(Cam1, new byte[] { 1 }, "application/vnd.apple.mpegurl");
        cache.Put(segment, new byte[] { 1 }, "video/mp2t");
        var token = TestContext.Current.CancellationToken;

        Assert.False((await proxy.SendAsync("GET", ProxyUrl.ToProxy(Cam1), NoHeaders, token)).FromCache);
        Assert.False((await proxy.SendAsync("HEAD", ProxyUrl.ToProxy(segment), NoHeaders, token)).FromCache);
        Assert.False((await proxy.SendAsync("GET", ProxyUrl.ToProxy(segment), new Dictionary<string, string> { ["Range"] = "bytes=0-1" }, token)).FromCache);
        Assert.False((await proxy.SendAsync("GET", ProxyUrl.ToProxy(segment), new Dictionary<string, string> { [StreamProxy.BypassCacheHeader] = "1" }, token)).FromCache);
        Assert.Equal(4, handler.Requests.Count);
        Assert.Equal(0, proxy.CacheHits);
    }

    [Fact]
    public async Task CacheDoesNotBypassTheWhitelist()
    {
        var foreign = new Uri("https://example.com/seg.ts");
        var (proxy, _, cache) = CreateWithCache();
        cache.Put(foreign, new byte[] { 1 }, "video/mp2t");

        var response = await proxy.SendAsync("GET", ProxyUrl.ToProxy(foreign), NoHeaders, TestContext.Current.CancellationToken);

        Assert.Equal(403, response.StatusCode);
    }

    private static (StreamProxy Proxy, FakeUpstreamHandler Handler, SegmentCache Cache) CreateWithCache()
    {
        var handler = new FakeUpstreamHandler((_, _) => Task.FromResult(Ok("upstream")));
        var cache = new SegmentCache(new FakeTimeProvider());
        var proxy = new StreamProxy(Whitelist(Cam1), () => handler, StreamProxy.DefaultTimeout) { SegmentCache = cache };
        return (proxy, handler, cache);
    }

    private static (StreamProxy Proxy, FakeUpstreamHandler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new FakeUpstreamHandler((request, _) => Task.FromResult(respond(request)));
        return (new StreamProxy(Whitelist(Cam1), () => handler, StreamProxy.DefaultTimeout), handler);
    }

    private static ProxyWhitelist Whitelist(params Uri[] cameras)
    {
        var whitelist = new ProxyWhitelist();
        whitelist.Reset(cameras);
        return whitelist;
    }

    private static HttpResponseMessage Ok(string body, string contentType = "text/plain") => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, MediaTypeHeaderValue.Parse(contentType)),
    };
}
