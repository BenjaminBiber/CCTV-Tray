#if DEBUG
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Discovery;

/// <summary>
/// Debug-Prüfung <c>--dev-discover &lt;url&gt;</c>: führt die Erkennung ohne Dialog aus, schreibt das Ergebnis als
/// JSON ins Log (Präfix <c>dev-discover:</c>) und beendet die App. Mit <c>--dev-discover-cancel=&lt;s&gt;</c> wird
/// nach s Sekunden abgebrochen und die Zeit bis zum Ende des Laufs protokolliert.
/// </summary>
public sealed class DevDiscover
{
    /// <summary>Kommandozeilenargument, gefolgt von der Seiten-URL.</summary>
    public const string Argument = "--dev-discover";

    private const string CancelArgument = "--dev-discover-cancel=";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly StreamDiscoveryService _discovery;
    private readonly ILogger<DevDiscover> _logger;

    /// <summary>
    /// Erzeugt die Prüfung.
    /// </summary>
    /// <param name="discovery">Erkennungsdienst.</param>
    /// <param name="logger">Logger.</param>
    public DevDiscover(StreamDiscoveryService discovery, ILogger<DevDiscover> logger)
    {
        _discovery = discovery;
        _logger = logger;
    }

    /// <summary>
    /// Führt die Prüfung aus und beendet danach die Anwendung.
    /// </summary>
    /// <param name="app">Die laufende Anwendung.</param>
    /// <param name="args">Kommandozeilenargumente.</param>
    public async Task RunAsync(Application app, IReadOnlyList<string> args)
    {
        var index = args.ToList().IndexOf(Argument);
        if (index < 0 || index + 1 >= args.Count || !Uri.TryCreate(args[index + 1], UriKind.Absolute, out var url))
        {
            _logger.LogError("dev-discover: URL fehlt oder ist ungültig");
            app.Shutdown(2);
            return;
        }

        using var cancellation = new CancellationTokenSource();
        var cancelAfter = args.Where(a => a.StartsWith(CancelArgument, StringComparison.Ordinal))
            .Select(a => double.TryParse(a[CancelArgument.Length..], System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : (double?)null)
            .FirstOrDefault();
        var cancelledAt = new Stopwatch();
        if (cancelAfter is { } seconds)
        {
            _ = Task.Delay(TimeSpan.FromSeconds(seconds)).ContinueWith(
                _ =>
                {
                    _logger.LogInformation("dev-discover: Abbrechen nach {Seconds} s", seconds);
                    cancelledAt.Start();
                    cancellation.Cancel();
                },
                TaskScheduler.FromCurrentSynchronizationContext());
        }

        var exitCode = 0;
        try
        {
            var progress = new Progress<string>(text => _logger.LogDebug("dev-discover: {Progress}", text));
            var outcome = await _discovery.DiscoverAsync(url, progress: progress, cancellationToken: cancellation.Token);
            _logger.LogInformation("dev-discover: {Json}", JsonSerializer.Serialize(outcome, JsonOptions));
            if (outcome.Results.Count == 0)
            {
                _logger.LogInformation("dev-discover: Keine Streams gefunden");
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("dev-discover: abgebrochen, Ende {Milliseconds} ms nach dem Abbrechen", cancelledAt.ElapsedMilliseconds);
            exitCode = 3;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "dev-discover: Fehler");
            exitCode = 1;
        }

        app.Shutdown(exitCode);
    }
}
#endif
