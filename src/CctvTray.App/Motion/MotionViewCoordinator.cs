using System.Windows.Threading;
using CctvTray.App.Flyout;
using CctvTray.Core.Motion;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Motion;

/// <summary>
/// Verbindet Bewegungserkennung, <see cref="MotionViewPolicy"/> und Flyout (specs/003 plan.md › UI-Anbindung):
/// markiert Kacheln, schaltet um, öffnet ohne Fokuswechsel und nimmt beides nach Ruhe zurück. Läuft auf dem UI-Thread.
/// </summary>
public sealed class MotionViewCoordinator : IDisposable
{
    private readonly MotionMonitorService _monitor;
    private readonly FlyoutController _flyout;
    private readonly ILogger<MotionViewCoordinator> _logger;
    private readonly MotionViewPolicy _policy;
    private readonly DispatcherTimer _timer;
    private readonly Dispatcher _dispatcher;

    /// <summary>Erzeugt den Koordinator; er arbeitet erst nach <see cref="Start"/>.</summary>
    /// <param name="monitor">Bewegungserkennung.</param>
    /// <param name="flyout">Flyout.</param>
    /// <param name="settings">Settings mit Abschnitt <c>motion</c>.</param>
    /// <param name="guard">Vollbild-Sperre.</param>
    /// <param name="time">Zeitquelle.</param>
    /// <param name="logger">Logger.</param>
    public MotionViewCoordinator(
        MotionMonitorService monitor,
        FlyoutController flyout,
        SettingsStore settings,
        FullscreenGuard guard,
        TimeProvider time,
        ILogger<MotionViewCoordinator> logger)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(guard);
        _monitor = monitor;
        _flyout = flyout;
        _logger = logger;
        _policy = new MotionViewPolicy(time, () => settings.Current.Motion, guard.IsBusy);
        _dispatcher = Dispatcher.CurrentDispatcher;
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Execute(_policy.Tick()), _dispatcher);
    }

    /// <summary>Meldet sich bei Erkennung und Flyout an.</summary>
    public void Start()
    {
        _monitor.MotionChanged += OnMotionChanged;
        _flyout.VisibilityChanged += OnVisibilityChanged;
        _flyout.UserInteracted += OnUserInteracted;
        _flyout.PinChanged += OnPinChanged;
        _timer.Start();
    }

    /// <summary>Verhält sich wie eine Bedienung (Debug-Argument <c>--dev-motion-interact</c>).</summary>
    public void SimulateInteraction() => OnUserInteracted(this, EventArgs.Empty);

    /// <inheritdoc />
    public void Dispose()
    {
        _timer.Stop();
        _monitor.MotionChanged -= OnMotionChanged;
        _flyout.VisibilityChanged -= OnVisibilityChanged;
        _flyout.UserInteracted -= OnUserInteracted;
        _flyout.PinChanged -= OnPinChanged;
    }

    private void OnMotionChanged(object? sender, MotionChangedEventArgs e) =>
        _dispatcher.BeginInvoke(() =>
        {
            _flyout.SendMotionState(e.CameraId, e.Active, e.Box);
            if (e.Active)
            {
                Execute(_policy.OnMotionStarted(e.CameraId));
            }
            else
            {
                _policy.OnMotionEnded(e.CameraId);
            }
        });

    private void OnVisibilityChanged(object? sender, EventArgs e)
    {
        if (_flyout.IsVisible)
        {
            _policy.OnFlyoutShown(byUser: !_flyout.ShownAutomatically);
        }
        else
        {
            _policy.OnFlyoutHidden();
        }
    }

    private void OnUserInteracted(object? sender, EventArgs e) => _policy.OnUserInteraction();

    private void OnPinChanged(object? sender, EventArgs e) => _policy.OnPinned(_flyout.IsPinned);

    private void Execute(MotionViewCommand? command)
    {
        if (command is null)
        {
            return;
        }

        LogCommand(_logger, command.Action, command.CameraId);
        switch (command.Action)
        {
            case MotionViewAction.ShowFlyoutNoActivate:
                _flyout.SendMotionView("select", command.CameraId);
                _flyout.ShowNoActivate();
                break;
            case MotionViewAction.SwitchToSingle:
                _flyout.SendMotionView("select", command.CameraId);
                break;
            case MotionViewAction.RestorePrevious:
                _flyout.SendMotionView("restore", null);
                break;
            case MotionViewAction.HideFlyout:
                _flyout.SendMotionView("restore", null);
                _flyout.Hide();
                break;
        }
    }

    // Kein [LoggerMessage]: Der Generator läuft im WPF-Hilfsprojekt (*_wpftmp.csproj) ab SDK 10.0.4xx doppelt (CS0757/CS0102).
    private static void LogCommand(ILogger logger, MotionViewAction action, Guid? cameraId) =>
        logger.LogInformation("Bewegung: Ansicht {Action} Kamera {Camera}", action, cameraId?.ToString() ?? "–");
}
