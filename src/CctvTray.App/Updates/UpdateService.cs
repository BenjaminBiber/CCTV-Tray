using System.Reflection;
using CctvTray.App.Tray;
using CctvTray.Core.Settings;
using CctvTray.Core.Updates;
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;

namespace CctvTray.App.Updates;

/// <summary>
/// Velopack-Updates aus den GitHub Releases (research.md › R12, FR-044): automatische Prüfung beim Start
/// höchstens alle 24 h, manuelle Prüfung aus dem Tray-Menü, Download im Hintergrund und
/// Benachrichtigung „Neu starten und aktualisieren“.
/// </summary>
public sealed class UpdateService
{
    private readonly ILogger<UpdateService> _logger;
    private readonly SettingsStore _settings;
    private readonly TrayIconService _tray;
    private readonly TimeProvider _time;
    private readonly UpdateManager? _manager;
    private int _running;

    /// <summary>
    /// Erzeugt den Dienst.
    /// </summary>
    /// <param name="logger">Logger.</param>
    /// <param name="settings">Konfiguration mit dem Zeitpunkt der letzten Prüfung.</param>
    /// <param name="tray">Tray-Icon für Benachrichtigungen.</param>
    /// <param name="time">Zeitquelle.</param>
    public UpdateService(ILogger<UpdateService> logger, SettingsStore settings, TrayIconService tray, TimeProvider time)
    {
        _logger = logger;
        _settings = settings;
        _tray = tray;
        _time = time;
        RepoUrl = typeof(UpdateService).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "UpdateRepoUrl")?.Value ?? string.Empty;
        try
        {
            _manager = new UpdateManager(new GithubSource(RepoUrl, null, false));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Update-Manager konnte nicht erzeugt werden");
        }
    }

    /// <summary>Repository, aus dessen Releases Updates kommen (MSBuild-Property <c>UpdateRepoUrl</c>).</summary>
    public string RepoUrl { get; }

    /// <summary>Gibt an, ob die App per Velopack installiert ist (im Dev-Lauf <see langword="false"/>).</summary>
    public bool IsInstalled => _manager?.IsInstalled == true;

    /// <summary>
    /// Prüft beim Start, sofern die letzte Prüfung länger als 24 h zurückliegt; meldet Fehler nur im Log.
    /// </summary>
    /// <returns>Task der Prüfung.</returns>
    public Task CheckOnStartupAsync()
    {
        if (!UpdateSchedule.IsDue(_settings.Current.LastUpdateCheckUtc, _time.GetUtcNow()))
        {
            _logger.LogInformation("Update-Prüfung übersprungen: letzte Prüfung {Last:u}", _settings.Current.LastUpdateCheckUtc);
            return Task.CompletedTask;
        }

        return CheckAsync(manual: false);
    }

    /// <summary>
    /// Prüft auf Updates, lädt ein gefundenes Update im Hintergrund und bietet den Neustart an.
    /// </summary>
    /// <param name="manual"><see langword="true"/> aus dem Tray-Menü: Ergebnis und Fehler werden gemeldet.</param>
    /// <returns>Task der Prüfung.</returns>
    public async Task CheckAsync(bool manual)
    {
        if (_manager is null || !_manager.IsInstalled)
        {
            _logger.LogInformation("Update-Prüfung übersprungen: App ist nicht installiert (Dev-Lauf)");
            if (manual)
            {
                _tray.ShowNotification("Updates", "Updates gibt es nur für die installierte App.");
            }

            return;
        }

        if (Interlocked.Exchange(ref _running, 1) == 1)
        {
            return;
        }

        try
        {
            var update = await _manager.CheckForUpdatesAsync();
            _settings.Save(_settings.Current with { LastUpdateCheckUtc = _time.GetUtcNow() });
            if (update is null)
            {
                _logger.LogInformation("Kein Update verfügbar");
                if (manual)
                {
                    _tray.ShowNotification("Updates", "CCTV Tray ist auf dem neuesten Stand.");
                }

                return;
            }

            var version = update.TargetFullRelease.Version;
            _logger.LogInformation("Update {Version} gefunden, Download startet", version);
            await _manager.DownloadUpdatesAsync(update);
            _logger.LogInformation("Update {Version} heruntergeladen", version);
            _tray.ShowNotification(
                "Update bereit",
                $"Version {version} ist heruntergeladen. Klicken: Neu starten und aktualisieren.",
                () => _manager.ApplyUpdatesAndRestart(update));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Update-Prüfung fehlgeschlagen");
            if (manual)
            {
                _tray.ShowNotification("Updates", "Die Update-Prüfung ist fehlgeschlagen. Details im Log.");
            }
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
        }
    }
}
