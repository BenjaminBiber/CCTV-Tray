using CctvTray.Core.Bridge;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;

namespace CctvTray.App.Web;

/// <summary>
/// Verbindet Host und Web-Oberfläche einer WebView über typisierte Nachrichten
/// (<c>contracts/webview-bridge.md</c>, research.md › R14). Nimmt nur Nachrichten von
/// <c>https://app.cctv.invalid/</c> an, loggt unbekannte Typen und ignoriert sie.
/// </summary>
public sealed class BridgeDispatcher
{
    private readonly ILogger<BridgeDispatcher> _logger;
    private CoreWebView2? _core;

    /// <summary>
    /// Erzeugt den Dispatcher.
    /// </summary>
    /// <param name="logger">Logger.</param>
    public BridgeDispatcher(ILogger<BridgeDispatcher> logger)
    {
        _logger = logger;
    }

    /// <summary>Eine gültige Nachricht der Web-Oberfläche ist eingetroffen (UI-Thread).</summary>
    public event EventHandler<WebMessage>? Received;

    /// <summary>
    /// Verbindet den Dispatcher mit einer WebView.
    /// </summary>
    /// <param name="core">Die WebView.</param>
    public void Attach(CoreWebView2 core)
    {
        ArgumentNullException.ThrowIfNull(core);
        if (_core is not null)
        {
            throw new InvalidOperationException("Der Dispatcher ist bereits mit einer WebView verbunden.");
        }

        _core = core;
        core.WebMessageReceived += OnWebMessageReceived;
    }

    /// <summary>
    /// Sendet eine Nachricht an die Web-Oberfläche. Ohne verbundene WebView wird nur geloggt.
    /// </summary>
    /// <param name="message">Die Nachricht.</param>
    public void Send(HostMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var json = BridgeProtocol.Serialize(message);
        if (_core is null)
        {
            _logger.LogDebug("Bridge: keine WebView verbunden, {Json} verworfen", json);
            return;
        }

        try
        {
            _core.PostWebMessageAsJson(json);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            _logger.LogWarning(ex, "Bridge: Nachricht {Type} nicht zugestellt", message.GetType().Name);
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        // Ursprung vollständig prüfen (Schema, Host, Standard-Port) statt nur per Präfix.
        if (!WebViewHost.IsAppUri(e.Source))
        {
            _logger.LogWarning("Bridge: Nachricht von fremder Quelle {Source} verworfen", e.Source);
            return;
        }

        string? json;
        try
        {
            json = e.WebMessageAsJson;
        }
        catch (ArgumentException)
        {
            json = null;
        }

        var result = BridgeProtocol.Parse(json);
        switch (result.Status)
        {
            case BridgeParseStatus.UnknownType:
                _logger.LogWarning("Bridge: unbekannter Nachrichtentyp {Type} ignoriert", result.Type);
                return;
            case BridgeParseStatus.Invalid:
                _logger.LogWarning("Bridge: ungültige Nachricht ({Error}, Typ {Type}) ignoriert", result.Error, result.Type);
                return;
        }

        if (result.Message is LogMessage log)
        {
            WriteLog(log);
        }

        try
        {
            Received?.Invoke(this, result.Message!);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bridge: Verarbeitung von {Type} fehlgeschlagen", result.Type);
        }
    }

    private void WriteLog(LogMessage log)
    {
        var level = log.Level switch
        {
            "debug" => LogLevel.Debug,
            "info" => LogLevel.Information,
            "warn" => LogLevel.Warning,
            "error" => LogLevel.Error,
            _ => LogLevel.Information,
        };
        var text = log.Stack is { Length: > 0 } ? $"{log.Message}\n{log.Stack}" : log.Message;
        _logger.Log(level, "Web: {Message}", BridgeProtocol.TruncateUtf8(text));
    }
}
