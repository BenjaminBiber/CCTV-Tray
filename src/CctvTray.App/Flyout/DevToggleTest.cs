#if DEBUG
using System.Windows;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Flyout;

/// <summary>
/// Debug-Prüfung <c>--dev-toggle-test</c>: öffnet das Flyout per Code, schließt es nach 2 s, öffnet es
/// nach 1 s wieder (innerhalb des Nachlaufs, also ohne neues <c>streams.start</c>), schließt es nach
/// <c>--dev-toggle-hold=&lt;s&gt;</c> Sekunden (Standard 5) endgültig, wartet den Nachlauf samt Einfrieren
/// ab und beendet die App. Jede Phase steht im Log (Präfix <c>toggle-test:</c>).
/// </summary>
public sealed class DevToggleTest
{
    /// <summary>Kommandozeilenargument, das die Prüfung startet.</summary>
    public const string Argument = "--dev-toggle-test";

    private const string HoldArgument = "--dev-toggle-hold=";

    private readonly FlyoutController _flyout;
    private readonly SettingsStore _settings;
    private readonly ILogger<DevToggleTest> _logger;

    /// <summary>
    /// Erzeugt die Prüfung.
    /// </summary>
    /// <param name="flyout">Das Flyout.</param>
    /// <param name="settings">Konfiguration (Nachlaufzeit).</param>
    /// <param name="logger">Logger.</param>
    public DevToggleTest(FlyoutController flyout, SettingsStore settings, ILogger<DevToggleTest> logger)
    {
        _flyout = flyout;
        _settings = settings;
        _logger = logger;
    }

    /// <summary>
    /// Führt die Prüfung aus und beendet danach die Anwendung.
    /// </summary>
    /// <param name="app">Die laufende Anwendung.</param>
    /// <param name="args">Kommandozeilenargumente.</param>
    public async Task RunAsync(Application app, IReadOnlyList<string> args)
    {
        var hold = args.Where(a => a.StartsWith(HoldArgument, StringComparison.Ordinal))
            .Select(a => int.TryParse(a[HoldArgument.Length..], out var s) ? s : 5)
            .DefaultIfEmpty(5)
            .First();
        var grace = _settings.Current.Playback.GraceSeconds;
        try
        {
            _logger.LogInformation("toggle-test: Phase 1 – öffnen");
            _flyout.Show();
            await Task.Delay(TimeSpan.FromSeconds(2));

            _logger.LogInformation("toggle-test: Phase 2 – schließen (sichtbar = {Visible})", _flyout.IsVisible);
            _flyout.Hide();
            await Task.Delay(TimeSpan.FromSeconds(1));

            _logger.LogInformation("toggle-test: Phase 3 – wieder öffnen innerhalb des Nachlaufs (sichtbar = {Visible})", _flyout.IsVisible);
            _flyout.Show();
            await Task.Delay(TimeSpan.FromSeconds(hold));

            _logger.LogInformation("toggle-test: Phase 4 – schließen, Nachlauf {Grace} s abwarten (sichtbar = {Visible})", grace, _flyout.IsVisible);
            _flyout.Hide();
            await Task.Delay(TimeSpan.FromSeconds(grace + 5));

            _logger.LogInformation("toggle-test: Ende (sichtbar = {Visible})", _flyout.IsVisible);
            app.Shutdown(0);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "toggle-test: fehlgeschlagen");
            app.Shutdown(1);
        }
    }
}
#endif
