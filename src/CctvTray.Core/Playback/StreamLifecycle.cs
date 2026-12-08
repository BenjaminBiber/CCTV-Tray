namespace CctvTray.Core.Playback;

/// <summary>
/// Zustandsautomat Stopped → Running → Grace → Stopped für alle Streams (data-model.md › 6.2, research.md › R6).
/// </summary>
public sealed class StreamLifecycle : IDisposable
{
    private readonly TimeProvider _timeProvider;
    private readonly Func<int> _graceSeconds;
    private readonly Lock _gate = new();
    private ITimer? _graceTimer;
    private long _generation;

    /// <summary>Erzeugt den Lebenszyklus im Zustand <see cref="StreamLifecycleState.Stopped"/>.</summary>
    /// <param name="timeProvider">Uhr für den Nachlauf-Timer.</param>
    /// <param name="graceSeconds">Liefert die aktuelle Nachlaufzeit in Sekunden (PlaybackSettings.graceSeconds).</param>
    public StreamLifecycle(TimeProvider timeProvider, Func<int> graceSeconds)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _graceSeconds = graceSeconds ?? throw new ArgumentNullException(nameof(graceSeconds));
    }

    /// <summary>Aktueller Zustand.</summary>
    public StreamLifecycleState State { get; private set; } = StreamLifecycleState.Stopped;

    /// <summary>Wird beim Eintritt in <see cref="StreamLifecycleState.Running"/> aus <see cref="StreamLifecycleState.Stopped"/> ausgelöst.</summary>
    public event EventHandler? StartStreams;

    /// <summary>Wird beim Eintritt in <see cref="StreamLifecycleState.Stopped"/> ausgelöst.</summary>
    public event EventHandler? StopStreams;

    /// <summary>Das Flyout wurde geöffnet.</summary>
    public void FlyoutOpened()
    {
        bool start;
        lock (_gate)
        {
            if (State == StreamLifecycleState.Running) return;
            CancelTimer();
            start = State == StreamLifecycleState.Stopped;
            State = StreamLifecycleState.Running;
        }

        if (start) StartStreams?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Das Flyout wurde geschlossen; startet den Nachlauf.</summary>
    public void FlyoutClosed()
    {
        lock (_gate)
        {
            if (State != StreamLifecycleState.Running) return;
            var seconds = Math.Max(0, _graceSeconds());
            if (seconds > 0)
            {
                State = StreamLifecycleState.Grace;
                var generation = ++_generation;
                _graceTimer = _timeProvider.CreateTimer(
                    _ => GraceElapsed(generation), null, TimeSpan.FromSeconds(seconds), Timeout.InfiniteTimeSpan);
                return;
            }

            State = StreamLifecycleState.Stopped;
        }

        StopStreams?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Gibt den Nachlauf-Timer frei.</summary>
    public void Dispose()
    {
        lock (_gate) CancelTimer();
    }

    private void GraceElapsed(long generation)
    {
        lock (_gate)
        {
            if (generation != _generation || State != StreamLifecycleState.Grace) return;
            CancelTimer();
            State = StreamLifecycleState.Stopped;
        }

        StopStreams?.Invoke(this, EventArgs.Empty);
    }

    private void CancelTimer()
    {
        _generation++;
        _graceTimer?.Dispose();
        _graceTimer = null;
    }
}
