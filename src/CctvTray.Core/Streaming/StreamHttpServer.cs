using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CctvTray.Core.Streaming;

/// <summary>
/// Kestrel-Server, der den HLS-Ordner einer Sendung nur unter <c>/live/&lt;token&gt;/</c> und nur an Clients
/// aus dem lokalen Netz ausliefert (spec 002 FR-103–FR-106).
/// </summary>
public sealed partial class StreamHttpServer : IAsyncDisposable
{
    private const string PlaylistContentType = "application/vnd.apple.mpegurl";
    private const string SegmentContentType = "video/mp2t";

    private readonly StreamHttpServerOptions _options;
    private readonly ViewerTracker _viewers;
    private readonly ILogger _logger;
    private WebApplication? _app;
    private volatile string _token;

    /// <summary>Erzeugt den Server, ohne ihn zu starten.</summary>
    /// <param name="options">Ordner, Token, Port und Bindungsadressen.</param>
    /// <param name="viewers">Zählt Playlist-Abrufe.</param>
    /// <param name="logger">Logger; Tokens erscheinen darin nur als <c>***</c>.</param>
    public StreamHttpServer(StreamHttpServerOptions options, ViewerTracker viewers, ILogger<StreamHttpServer>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(viewers);
        ArgumentException.ThrowIfNullOrEmpty(options.Token);
        if (options.BindAddresses.Count == 0)
        {
            throw new ArgumentException("Mindestens eine Bindungsadresse ist nötig.", nameof(options));
        }

        _options = options;
        _token = options.Token;
        _viewers = viewers;
        _logger = logger ?? NullLogger<StreamHttpServer>.Instance;
    }

    /// <summary>Tatsächlich gebundener Port (nach <see cref="StartAsync"/>).</summary>
    public int Port { get; private set; }

    /// <summary>Startet Kestrel.</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Ein Task, der nach dem Binden endet.</returns>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_app is not null)
        {
            throw new InvalidOperationException("Der Server läuft bereits.");
        }

        // Leerer Builder ohne Logging-Provider: Kestrel und Hosting protokollieren keine Pfade (und damit keine Tokens).
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxConcurrentConnections = 32;
            kestrel.Limits.MaxRequestHeadersTotalSize = 8 * 1024;
            kestrel.Limits.MaxRequestBodySize = 0;
            foreach (var address in _options.BindAddresses)
            {
                kestrel.Listen(address, _options.Port);
            }
        });

        var app = builder.Build();
        app.Run(HandleAsync);
        await app.StartAsync(cancellationToken).ConfigureAwait(false);
        _app = app;

        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
        var first = addresses?.Addresses.FirstOrDefault();
        Port = first is null ? _options.Port : new Uri(first).Port;
        LogStarted(_logger, string.Join(", ", _options.BindAddresses), Port);
    }

    /// <summary>Ersetzt den Token sofort: Anfragen mit dem alten Token bekommen danach 404.</summary>
    /// <param name="token">Neuer Token.</param>
    public void ChangeToken(string token)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);
        _token = token;
    }

    /// <summary>Stoppt Kestrel und gibt den Port frei.</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Ein Task, der nach dem Stoppen endet.</returns>
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        var app = _app;
        if (app is null)
        {
            return;
        }

        _app = null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            await app.StopAsync(timeout.Token).ConfigureAwait(false);
        }
        finally
        {
            await app.DisposeAsync().ConfigureAwait(false);
            LogStopped(_logger);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    /// <summary>Ersetzt das Token-Segment eines Pfads durch <c>***</c>.</summary>
    /// <param name="path">Pfad der Anfrage.</param>
    /// <returns>Der maskierte Pfad.</returns>
    public static string MaskPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return "/";
        }

        return LivePathRegex().Replace(path, "/live/***");
    }

    private async Task HandleAsync(HttpContext context)
    {
        var request = context.Request;
        var response = context.Response;
        var remote = context.Connection.RemoteIpAddress;

        if (!LanClientFilter.IsAllowed(remote))
        {
            LogRejected(_logger, request.Method, MaskPath(request.Path.Value), remote?.ToString() ?? "?", "kein LAN-Client");
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
        {
            response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            response.Headers.Allow = "GET, HEAD";
            return;
        }

        if (!TryParse(request.Path.Value, out var token, out var fileName) || !StreamToken.Matches(_token, token))
        {
            LogRejected(_logger, request.Method, MaskPath(request.Path.Value), remote!.ToString(), "unbekannter Pfad");
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var isPlaylist = fileName == StreamUrlBuilder.PlaylistName;
        FileStream stream;
        try
        {
            stream = new FileStream(
                Path.Combine(_options.Directory, fileName),
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 1,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or IOException)
        {
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await using (stream.ConfigureAwait(false))
        {
            response.StatusCode = StatusCodes.Status200OK;
            response.ContentType = isPlaylist ? PlaylistContentType : SegmentContentType;
            response.ContentLength = stream.Length;
            response.Headers.AccessControlAllowOrigin = "*";
            if (isPlaylist)
            {
                response.Headers.CacheControl = "no-cache";
            }

            if (isPlaylist && HttpMethods.IsGet(request.Method))
            {
                _viewers.Hit(remote!);
            }

            if (HttpMethods.IsGet(request.Method))
            {
                await stream.CopyToAsync(response.Body, context.RequestAborted).ConfigureAwait(false);
            }
        }
    }

    private static bool TryParse(string? path, out string token, out string fileName)
    {
        token = "";
        fileName = "";
        if (path is null)
        {
            return false;
        }

        var match = RouteRegex().Match(path);
        if (!match.Success)
        {
            return false;
        }

        token = match.Groups["token"].Value;
        fileName = match.Groups["file"].Value;
        return true;
    }

    [GeneratedRegex(@"^/live/(?<token>[A-Za-z0-9_-]+)/(?<file>index\.m3u8|seg_\d{5}\.ts)$", RegexOptions.CultureInvariant)]
    private static partial Regex RouteRegex();

    [GeneratedRegex(@"^/live/[^/]*", RegexOptions.CultureInvariant)]
    private static partial Regex LivePathRegex();

    [LoggerMessage(Level = LogLevel.Information, Message = "Stream-Server gestartet auf {Addresses}, Port {Port}, Pfad /live/***/")]
    private static partial void LogStarted(ILogger logger, string addresses, int port);

    [LoggerMessage(Level = LogLevel.Information, Message = "Stream-Server gestoppt")]
    private static partial void LogStopped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Abgewiesen: {Method} {Path} von {Remote} ({Reason})")]
    private static partial void LogRejected(ILogger logger, string method, string path, string remote, string reason);
}
