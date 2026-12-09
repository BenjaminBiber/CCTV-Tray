using CctvTray.Core.Settings;

namespace CctvTray.Core.Motion;

/// <summary>
/// Entscheidet, wann die Ansicht bei Bewegung umschaltet, der Monitor aufgeht und wann beides zurückgenommen wird
/// (specs/003 US1/US2, FR-205, FR-206). Reiner Zustandsautomat; nicht threadsicher, der Aufrufer serialisiert.
/// </summary>
public sealed class MotionViewPolicy
{
    /// <summary>Mindestverweildauer auf einer Kamera, bevor zu einer anderen gewechselt wird.</summary>
    public static readonly TimeSpan MinDwell = TimeSpan.FromSeconds(5);

    private readonly TimeProvider _time;
    private readonly Func<MotionSettings> _settings;
    private readonly Func<bool> _fullscreenBusy;
    private readonly HashSet<Guid> _active = [];
    private readonly Dictionary<Guid, DateTimeOffset> _cooldownUntil = [];
    private DateTimeOffset? _lastInteraction;
    private DateTimeOffset _quietSince;
    private DateTimeOffset _shownAt;

    /// <summary>Erzeugt die Policy.</summary>
    /// <param name="time">Zeitquelle.</param>
    /// <param name="settings">Liefert die aktuellen Einstellungen <c>motion</c>.</param>
    /// <param name="fullscreenBusy">Liefert <c>true</c>, wenn Vollbild oder „Nicht stören“ das Öffnen verbietet.</param>
    public MotionViewPolicy(TimeProvider time, Func<MotionSettings> settings, Func<bool> fullscreenBusy)
    {
        _time = time;
        _settings = settings;
        _fullscreenBusy = fullscreenBusy;
    }

    /// <summary>Aktueller Modus.</summary>
    public MotionViewMode Mode { get; private set; }

    /// <summary>Kamera, auf die automatisch umgeschaltet wurde, sonst <c>null</c>.</summary>
    public Guid? CurrentCamera { get; private set; }

    /// <summary><c>true</c>, solange das Flyout sichtbar ist.</summary>
    public bool FlyoutVisible { get; private set; }

    /// <summary><c>true</c>, solange das Flyout angeheftet ist.</summary>
    public bool Pinned { get; private set; }

    /// <summary>Bewegung auf einer überwachten Kamera hat begonnen.</summary>
    /// <param name="cameraId">Kamera.</param>
    /// <returns>Befehl oder <c>null</c>, wenn nur markiert wird.</returns>
    public MotionViewCommand? OnMotionStarted(Guid cameraId)
    {
        _active.Add(cameraId);
        var settings = _settings();
        var now = _time.GetUtcNow();
        if (!settings.Enabled)
        {
            return null;
        }

        if (!FlyoutVisible)
        {
            if (!settings.AutoOpen
                || (_cooldownUntil.TryGetValue(cameraId, out var until) && now < until)
                || _fullscreenBusy())
            {
                return null;
            }

            Enter(MotionViewMode.AutoShown, cameraId, now);
            return new MotionViewCommand(MotionViewAction.ShowFlyoutNoActivate, cameraId);
        }

        if (!settings.AutoSwitch || CurrentCamera == cameraId)
        {
            return null;
        }

        if (Mode == MotionViewMode.Idle)
        {
            if (_lastInteraction is { } last && now - last < TimeSpan.FromSeconds(settings.InteractionGraceSeconds))
            {
                return null;
            }

            Enter(MotionViewMode.AutoSwitched, cameraId, now);
            return new MotionViewCommand(MotionViewAction.SwitchToSingle, cameraId);
        }

        if (now - _shownAt < MinDwell)
        {
            return null;
        }

        Enter(Mode, cameraId, now);
        return new MotionViewCommand(MotionViewAction.SwitchToSingle, cameraId);
    }

    /// <summary>Bewegung auf einer Kamera hat geendet.</summary>
    /// <param name="cameraId">Kamera.</param>
    public void OnMotionEnded(Guid cameraId)
    {
        if (_active.Remove(cameraId) && _active.Count == 0)
        {
            _quietSince = _time.GetUtcNow();
        }
    }

    /// <summary>Prüft die Ruhezeit; regelmäßig (etwa jede Sekunde) aufrufen.</summary>
    /// <returns>Befehl zum Zurückkehren bzw. Schließen oder <c>null</c>.</returns>
    public MotionViewCommand? Tick()
    {
        var now = _time.GetUtcNow();
        if (Mode == MotionViewMode.Idle || _active.Count > 0
            || now - Max(_quietSince, _shownAt) < TimeSpan.FromSeconds(_settings().QuietSeconds))
        {
            return null;
        }

        var mode = Mode;
        if (mode == MotionViewMode.AutoShown && CurrentCamera is { } camera)
        {
            _cooldownUntil[camera] = now + TimeSpan.FromSeconds(_settings().ReopenCooldownSeconds);
        }

        Reset();
        return mode == MotionViewMode.AutoShown
            ? new MotionViewCommand(MotionViewAction.HideFlyout)
            : new MotionViewCommand(MotionViewAction.RestorePrevious);
    }

    /// <summary>Der Nutzer hat geklickt, getippt oder das Kontextmenü benutzt.</summary>
    public void OnUserInteraction()
    {
        _lastInteraction = _time.GetUtcNow();
        Reset();
    }

    /// <summary>Das Flyout ist sichtbar geworden.</summary>
    /// <param name="byUser"><c>true</c>, wenn der Nutzer es geöffnet hat (zählt als Bedienung).</param>
    public void OnFlyoutShown(bool byUser)
    {
        FlyoutVisible = true;
        if (byUser)
        {
            OnUserInteraction();
        }
    }

    /// <summary>Das Flyout wurde verborgen (vom Nutzer oder automatisch).</summary>
    public void OnFlyoutHidden()
    {
        FlyoutVisible = false;
        Reset();
    }

    /// <summary>Das Flyout wurde angeheftet oder gelöst.</summary>
    /// <param name="pinned">Neuer Zustand.</param>
    public void OnPinned(bool pinned)
    {
        Pinned = pinned;
        if (pinned)
        {
            Reset();
        }
    }

    private void Enter(MotionViewMode mode, Guid cameraId, DateTimeOffset now)
    {
        Mode = mode;
        CurrentCamera = cameraId;
        _shownAt = now;
    }

    private void Reset()
    {
        Mode = MotionViewMode.Idle;
        CurrentCamera = null;
    }

    private static DateTimeOffset Max(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;
}
