using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows.Interop;
using CctvTray.Core.Discovery;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;

namespace CctvTray.App.Discovery;

/// <summary>
/// Erkennt HLS-Streams auf einer Webseite (research.md › R8, FR-032–FR-034): lädt die Seite in einer eigenen,
/// unsichtbaren WebView2 (InPrivate, eigener Benutzerdaten-Ordner), schneidet alle Playlist-Anfragen mit,
/// lädt jede Playlist einmal und dedupliziert über <see cref="PlaylistClassifier"/>. Es gibt keine Klicks und
/// keine Skripte; Pop-ups, Downloads, Dialoge und Berechtigungen werden abgelehnt. Muss im UI-Thread laufen.
/// </summary>
public sealed class StreamDiscoveryService
{
    /// <summary>Name des Benutzerdaten-Ordners im Basisordner.</summary>
    public const string UserDataFolderName = "WebView2-discovery";

    /// <summary>Höchstdauer des Mitschnitts nach dem Laden der Seite.</summary>
    public static readonly TimeSpan CaptureWindow = TimeSpan.FromSeconds(15);

    /// <summary>Ruhezeit ohne neue Playlist, nach der ein Lauf mit Treffern vorzeitig endet.</summary>
    public static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(5);

    /// <summary>Höchstdauer bis <c>NavigationCompleted</c>; danach wird trotzdem mitgeschnitten.</summary>
    public static readonly TimeSpan NavigationTimeout = TimeSpan.FromSeconds(30);

    private const int MaxPlaylistBytes = 1_048_576;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    private readonly SettingsStore _settings;
    private readonly ILogger<StreamDiscoveryService> _logger;

    /// <summary>
    /// Erzeugt den Dienst.
    /// </summary>
    /// <param name="settings">Konfiguration; liefert die vorhandenen Kameras für die Duplikat-Markierung.</param>
    /// <param name="logger">Logger.</param>
    public StreamDiscoveryService(SettingsStore settings, ILogger<StreamDiscoveryService> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    /// <summary>Benutzerdaten-Ordner der Erkennungs-WebView (<c>&lt;Basisordner&gt;\WebView2-discovery</c>).</summary>
    public static string UserDataFolder => Path.Combine(SettingsStore.ResolveHome(), UserDataFolderName);

    /// <summary>
    /// Untersucht eine Seite.
    /// </summary>
    /// <param name="pageUrl">Absolute http/https-Adresse der Seite.</param>
    /// <param name="existing">Vorhandene Kameras; schon eingerichtete Streams werden markiert.</param>
    /// <param name="progress">Fortschrittstexte für den Dialog.</param>
    /// <param name="cancellationToken">Bricht den Lauf sofort ab.</param>
    /// <returns>Die gefundenen Streams.</returns>
    /// <exception cref="OperationCanceledException">Der Lauf wurde abgebrochen.</exception>
    public async Task<DiscoveryOutcome> DiscoverAsync(
        Uri pageUrl,
        IReadOnlyList<Camera>? existing = null,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pageUrl);
        var stopwatch = Stopwatch.StartNew();
        existing ??= _settings.Current.Cameras;
        _logger.LogInformation("Erkennung startet für {Url}", pageUrl);
        progress?.Report("Seite wird geladen …");

        using var cancelLog = cancellationToken.Register(() => _logger.LogInformation("Erkennung: Abbruch angefordert"));
        using var http = CreateHttpClient(pageUrl);
        using var window = CreateHiddenWindow();
        Task<CoreWebView2Controller>? creating = null;
        CoreWebView2Controller? controller = null;
        try
        {
            Directory.CreateDirectory(UserDataFolder);
            var environment = await CoreWebView2Environment.CreateAsync(null, UserDataFolder).WaitAsync(cancellationToken);
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.IsInPrivateModeEnabled = true;
            options.ProfileName = "discovery";
            creating = environment.CreateCoreWebView2ControllerAsync(window.Handle, options);
            controller = await creating.WaitAsync(cancellationToken);
            controller.Bounds = new System.Drawing.Rectangle(0, 0, 1280, 720);
            controller.IsVisible = true;

            var capture = new PlaylistCapture(http, _logger, cancellationToken);
            var core = controller.CoreWebView2;
            Configure(core, capture);

            var navigation = new TaskCompletionSource<CoreWebView2NavigationCompletedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
            core.NavigationCompleted += (_, e) => navigation.TrySetResult(e);
            core.Navigate(pageUrl.AbsoluteUri);

            var completed = await Task.WhenAny(navigation.Task, Task.Delay(NavigationTimeout, cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
            if (completed == navigation.Task && !navigation.Task.Result.IsSuccess && capture.Count == 0)
            {
                var status = navigation.Task.Result.WebErrorStatus;
                _logger.LogWarning("Erkennung: Seite {Url} nicht geladen ({Status})", pageUrl, status);
                return new DiscoveryOutcome(pageUrl, null, [], $"Die Seite konnte nicht geladen werden ({status}).", 0, stopwatch.Elapsed);
            }

            if (completed != navigation.Task)
            {
                _logger.LogWarning("Erkennung: Seite {Url} nach {Timeout} s nicht fertig geladen, schneide trotzdem mit", pageUrl, NavigationTimeout.TotalSeconds);
            }

            await CollectAsync(capture, progress, cancellationToken);
            var title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? null : core.DocumentTitle;
            var loaded = await capture.LoadedAsync();
            cancellationToken.ThrowIfCancellationRequested();

            var streams = PlaylistClassifier.Classify(loaded);
            var results = DiscoveryResults.Build(streams, title, existing);
            _logger.LogInformation(
                "Erkennung für {Url} fertig nach {Seconds:F1} s: {Captured} Playlist-Adressen, {Loaded} geladen, {Found} Streams",
                pageUrl, stopwatch.Elapsed.TotalSeconds, capture.Count, loaded.Count, results.Count);
            return new DiscoveryOutcome(pageUrl, title, results, null, capture.Count, stopwatch.Elapsed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Erkennung für {Url} nach {Seconds:F1} s abgebrochen", pageUrl, stopwatch.Elapsed.TotalSeconds);
            throw;
        }
        finally
        {
            // Umgebung freigeben: Controller schließen, auch wenn er erst nach einem Abbruch fertig wird.
            if (controller is not null)
            {
                controller.Close();
            }
            else
            {
                creating?.ContinueWith(
                    task => task.Result.Close(),
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnRanToCompletion,
                    TaskScheduler.FromCurrentSynchronizationContext());
            }
        }
    }

    private async Task CollectAsync(PlaylistCapture capture, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        var started = Stopwatch.StartNew();
        var lastReport = "";
        while (started.Elapsed < CaptureWindow)
        {
            var remaining = (int)Math.Ceiling((CaptureWindow - started.Elapsed).TotalSeconds);
            var report = $"Suche nach Streams … {capture.Count} Playlist(s) gefunden, noch höchstens {remaining} s";
            if (report != lastReport)
            {
                progress?.Report(report);
                lastReport = report;
            }

            if (capture.Count > 0 && capture.SinceLastNew > QuietPeriod)
            {
                _logger.LogDebug("Erkennung: {Seconds} s keine neue Playlist, Mitschnitt endet", QuietPeriod.TotalSeconds);
                return;
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private void Configure(CoreWebView2 core, PlaylistCapture capture)
    {
        var settings = core.Settings;
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultScriptDialogsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.IsWebMessageEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        core.IsMuted = true;

        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.DownloadStarting += (_, e) => e.Cancel = true;
        core.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;        core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        core.ProcessFailed += (_, e) => _logger.LogWarning("Erkennung: WebView2-Prozess ausgefallen ({Kind})", e.ProcessFailedKind);

        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        core.WebResourceRequested += (_, e) =>
        {
            if (Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri) && PlaylistClassifier.IsPlaylistRequest(uri))
            {
                capture.Add(uri);
            }
        };
        core.WebResourceResponseReceived += (_, e) =>
        {
            var headers = e.Response.Headers;
            var contentType = headers.Contains("Content-Type") ? headers.GetHeader("Content-Type") : null;
            if (PlaylistClassifier.IsPlaylistContentType(contentType)
                && Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                capture.Add(uri);
            }
        };
    }

    private static HwndSource CreateHiddenWindow()
    {
        const int wsPopup = unchecked((int)0x80000000);
        const int wsExToolWindow = 0x00000080;
        return new HwndSource(new HwndSourceParameters("CCTVTray.Discovery", 1280, 720)
        {
            WindowStyle = wsPopup,
            ExtendedWindowStyle = wsExToolWindow,
            PositionX = -32000,
            PositionY = -32000,
        });
    }

    private static HttpClient CreateHttpClient(Uri pageUrl)
    {
        var handler = new SocketsHttpHandler
        {
            UseCookies = true,
            CookieContainer = new CookieContainer(),
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            AutomaticDecompression = DecompressionMethods.All,
        };
        var client = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = MaxPlaylistBytes,
        };
        client.DefaultRequestHeaders.Referrer = pageUrl;
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) CCTVTray");
        return client;
    }
}
