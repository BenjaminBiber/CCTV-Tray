using System.Collections.Concurrent;
using System.IO;
using System.Net;
using CctvTray.Core.Motion;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Motion;

/// <summary>
/// Debug-Argument <c>--dev-serve-folder &lt;ordner&gt; [--dev-serve-port &lt;port&gt;]</c>: liefert einen Ordner unter
/// <c>http://127.0.0.1:&lt;port&gt;/</c> aus, damit die Prüfclips aus <c>tools/make-motion-clips.ps1</c> als Kameras
/// eingetragen werden können. <c>&lt;clip&gt;/live.m3u8</c> spielt <c>&lt;clip&gt;/index.m3u8</c> als Live-Stream ab dem
/// ersten Abruf ab (<see cref="SimulatedLivePlaylist"/>), <c>&lt;clip&gt;/loop.m3u8</c> wiederholt ihn endlos.
/// </summary>
public sealed class DevServeFolder : IAsyncDisposable
{
    /// <summary>Argument mit dem Ordner.</summary>
    public const string Argument = "--dev-serve-folder";

    /// <summary>Argument mit dem Port.</summary>
    public const string PortArgument = "--dev-serve-port";

    /// <summary>Standard-Port.</summary>
    public const int DefaultPort = 47130;

    /// <summary>Name der simulierten Live-Playlist im Clipordner.</summary>
    public const string LiveName = "live.m3u8";

    /// <summary>Name der endlos wiederholten Live-Playlist im Clipordner (Dauertest).</summary>
    public const string LoopName = "loop.m3u8";

    private readonly string _folder;
    private readonly int _port;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<string, long> _firstRequest = new(StringComparer.OrdinalIgnoreCase);
    private WebApplication? _app;

    /// <summary>Erzeugt den Server, ohne ihn zu starten.</summary>
    /// <param name="folder">Auszuliefernder Ordner.</param>
    /// <param name="port">Port auf 127.0.0.1.</param>
    /// <param name="time">Zeitquelle für die Live-Simulation.</param>
    /// <param name="logger">Logger.</param>
    public DevServeFolder(string folder, int port, TimeProvider time, ILogger logger)
    {
        _folder = Path.GetFullPath(folder);
        _port = port;
        _time = time;
        _logger = logger;
    }

    /// <summary>Startet den Server.</summary>
    /// <returns>Abschluss nach dem Binden.</returns>
    public async Task StartAsync()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, _port));
        var app = builder.Build();
        app.Run(HandleAsync);
        await app.StartAsync().ConfigureAwait(false);
        _app = app;
        _logger.LogInformation("dev-serve-folder: {Folder} unter http://127.0.0.1:{Port}/", _folder, _port);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_app is { } app)
        {
            _app = null;
            await app.StopAsync().ConfigureAwait(false);
            await app.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task HandleAsync(HttpContext context)
    {
        var relative = Uri.UnescapeDataString(context.Request.Path.Value ?? "/").TrimStart('/');
        var path = Path.GetFullPath(Path.Combine(_folder, relative));
        if (!path.StartsWith(_folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var name = Path.GetFileName(path);
        if (name.Equals(LiveName, StringComparison.OrdinalIgnoreCase) || name.Equals(LoopName, StringComparison.OrdinalIgnoreCase))
        {
            await ServeLiveAsync(context, path, loop: name.Equals(LoopName, StringComparison.OrdinalIgnoreCase)).ConfigureAwait(false);
            return;
        }

        if (!File.Exists(path))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.ContentType = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".m3u8" => "application/vnd.apple.mpegurl",
            ".mp4" or ".m4s" => "video/mp4",
            _ => "video/mp2t",
        };
        await context.Response.SendFileAsync(path).ConfigureAwait(false);
    }

    private async Task ServeLiveAsync(HttpContext context, string livePath, bool loop)
    {
        var vodPath = Path.Combine(Path.GetDirectoryName(livePath)!, "index.m3u8");
        if (!File.Exists(vodPath))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var request = context.Request;
        var baseUri = new Uri($"{request.Scheme}://{request.Host}{request.Path}");
        var vod = HlsPlaylistParser.Parse(await File.ReadAllTextAsync(vodPath).ConfigureAwait(false), baseUri);
        if (vod is null)
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            return;
        }

        var first = _firstRequest.GetOrAdd(livePath, _ =>
        {
            _logger.LogInformation("dev-serve-folder: Clipstart {Clip}", Path.GetFileName(Path.GetDirectoryName(livePath)));
            return _time.GetTimestamp();
        });
        context.Response.ContentType = "application/vnd.apple.mpegurl";
        context.Response.Headers.CacheControl = "no-cache";
        await context.Response.WriteAsync(SimulatedLivePlaylist.Build(vod, _time.GetElapsedTime(first), loop)).ConfigureAwait(false);
    }
}
