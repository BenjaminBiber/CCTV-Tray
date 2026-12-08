using System.Net;
using System.Net.Sockets;
using System.Text;

namespace CctvTray.Core.Tests.Playback;

/// <summary>
/// Lokaler Server, der sich wie die Referenzkamera verhält: ohne Cookie <c>302</c> auf
/// <c>?cookieCheck=1</c> mit <c>Set-Cookie</c>, danach <c>200</c> mit Sitzungs-Cookie.
/// </summary>
internal sealed class CookieRedirectServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _stop = new();
    private int _redirects;
    private int _sessionSeen;

    private CookieRedirectServer(int port)
    {
        _listener.Prefixes.Add($"http://localhost:{port}/");
        Playlist = new Uri($"http://localhost:{port}/hls/cam1/index.m3u8");
    }

    public Uri Playlist { get; }

    public int Redirects => Volatile.Read(ref _redirects);

    public bool SessionCookieSeen => Volatile.Read(ref _sessionSeen) != 0;

    public static CookieRedirectServer Start()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        var server = new CookieRedirectServer(port);
        server._listener.Start();
        _ = server.LoopAsync();
        return server;
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Close();
        _stop.Dispose();
    }

    private async Task LoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception) when (_stop.IsCancellationRequested)
            {
                return;
            }
            catch (HttpListenerException)
            {
                return;
            }

            Handle(context);
        }
    }

    private void Handle(HttpListenerContext context)
    {
        var request = context.Request;
        var response = context.Response;
        if (request.Cookies["hlsSession"] is not null)
        {
            Interlocked.Exchange(ref _sessionSeen, 1);
        }

        if (request.Cookies["cookieCheck"] is null)
        {
            Interlocked.Increment(ref _redirects);
            response.StatusCode = 302;
            response.AddHeader("Set-Cookie", "cookieCheck=1; Path=/; SameSite=None; Partitioned");
            response.AddHeader("Location", request.Url!.AbsolutePath + "?cookieCheck=1");
            response.Close();
            return;
        }

        var body = Encoding.UTF8.GetBytes("#EXTM3U\n#EXT-X-VERSION:3\n");
        response.StatusCode = 200;
        response.ContentType = "application/vnd.apple.mpegurl";
        response.AddHeader("Set-Cookie", "hlsSession=6b0f; Path=/; Partitioned");
        response.Close(body, willBlock: true);
    }
}
