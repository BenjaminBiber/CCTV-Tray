using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace CctvTray.App.Web;

/// <summary>
/// Stellt die gemeinsame WebView2-Umgebung bereit und richtet WebViews für die gebündelte
/// Web-Oberfläche auf <c>https://app.cctv.invalid/</c> ein (research.md › R1, R14).
/// </summary>
public sealed class WebViewHost
{
    /// <summary>Virtueller Host der Web-Oberfläche.</summary>
    public const string AppHost = "app.cctv.invalid";

    /// <summary>Ursprung der Web-Oberfläche mit abschließendem Schrägstrich.</summary>
    public const string AppOrigin = "https://" + AppHost + "/";

    private readonly StreamProxyHandler _proxy;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<WebViewHost> _logger;
    private readonly Lazy<Task<CoreWebView2Environment>> _environment;

    /// <summary>
    /// Erzeugt den Host.
    /// </summary>
    /// <param name="proxy">Proxy für HLS-Anfragen, wird an jeder WebView registriert.</param>
    /// <param name="loggerFactory">Fabrik für die Logger der Bridges.</param>
    public WebViewHost(StreamProxyHandler proxy, ILoggerFactory loggerFactory)
    {
        _proxy = proxy;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<WebViewHost>();
        _environment = new Lazy<Task<CoreWebView2Environment>>(CreateEnvironmentAsync);
    }

    /// <summary>Ordner mit den Benutzerdaten der WebView2 (<c>%LocalAppData%\CCTV Tray\WebView2</c>).</summary>
    public static string UserDataFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CCTV Tray", "WebView2");

    /// <summary>Ordner der gebündelten Web-Oberfläche neben der Anwendung.</summary>
    public static string WebRoot { get; } = Path.Combine(AppContext.BaseDirectory, "Web", "wwwroot");

    /// <summary>
    /// Liefert die gemeinsame WebView2-Umgebung; sie wird beim ersten Aufruf erzeugt.
    /// </summary>
    public Task<CoreWebView2Environment> GetEnvironmentAsync() => _environment.Value;

    /// <summary>
    /// Initialisiert eine WebView mit der gemeinsamen Umgebung, Sicherheits-Einstellungen,
    /// Stream-Proxy und Bridge und navigiert zur Startseite.
    /// </summary>
    /// <param name="control">Die WebView im Fenster.</param>
    /// <param name="startPage">Seite relativ zu <c>wwwroot</c>, etwa <c>monitor.html</c>.</param>
    /// <returns>Die Bridge dieser WebView.</returns>
    public async Task<BridgeDispatcher> AttachAsync(WebView2 control, string startPage)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentException.ThrowIfNullOrWhiteSpace(startPage);

        var environment = await GetEnvironmentAsync();
        await control.EnsureCoreWebView2Async(environment);
        var core = control.CoreWebView2;

        var settings = core.Settings;
#if DEBUG
        settings.AreDevToolsEnabled = true;
        settings.AreBrowserAcceleratorKeysEnabled = true;
#else
        settings.AreDevToolsEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
#endif
        settings.AreDefaultContextMenusEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.IsWebMessageEnabled = true;

        core.SetVirtualHostNameToFolderMapping(AppHost, WebRoot, CoreWebView2HostResourceAccessKind.Deny);
        core.NavigationStarting += (_, e) => CancelForeignNavigation(e.Uri, () => e.Cancel = true, "Navigation");
        core.FrameNavigationStarting += (_, e) => CancelForeignNavigation(e.Uri, () => e.Cancel = true, "Frame-Navigation");
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            _logger.LogWarning("Neues Fenster für {Uri} abgelehnt", e.Uri);
        };
        core.ProcessFailed += (_, e) =>
            _logger.LogError("WebView2-Prozess ausgefallen: {Kind} ({Reason}, Exit {ExitCode})", e.ProcessFailedKind, e.Reason, e.ExitCode);

        _proxy.Register(core);
        var bridge = new BridgeDispatcher(_loggerFactory.CreateLogger<BridgeDispatcher>());
        bridge.Attach(core);

        var url = AppOrigin + startPage.TrimStart('/');
        _logger.LogInformation("WebView navigiert zu {Url}", url);
        core.Navigate(url);
        return bridge;
    }

    /// <summary>
    /// Prüft, ob eine Adresse zur Web-Oberfläche gehört (<c>https://app.cctv.invalid/…</c>).
    /// </summary>
    /// <param name="uri">Die Adresse.</param>
    public static bool IsAppUri(string? uri) =>
        Uri.TryCreate(uri, UriKind.Absolute, out var parsed)
        && parsed.Scheme == Uri.UriSchemeHttps
        && string.Equals(parsed.Host, AppHost, StringComparison.OrdinalIgnoreCase)
        && parsed.IsDefaultPort;

    private async Task<CoreWebView2Environment> CreateEnvironmentAsync()
    {
        Directory.CreateDirectory(UserDataFolder);
        var environment = await CoreWebView2Environment.CreateAsync(null, UserDataFolder);
        _logger.LogInformation("WebView2-Runtime {Version}, Benutzerdaten {Folder}", environment.BrowserVersionString, UserDataFolder);
        return environment;
    }

    private void CancelForeignNavigation(string uri, Action cancel, string kind)
    {
        if (IsAppUri(uri))
        {
            return;
        }

        cancel();
        _logger.LogWarning("{Kind} zu fremder Adresse {Uri} abgebrochen", kind, uri);
    }
}
