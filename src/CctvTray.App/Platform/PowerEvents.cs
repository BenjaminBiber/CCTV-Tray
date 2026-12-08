using System.Net.NetworkInformation;
using System.Windows;
using CctvTray.App.Flyout;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace CctvTray.App.Platform;

/// <summary>
/// Beobachtet Standby-Ende und wiederkehrendes Netzwerk und schickt dann <c>network.resume</c> an die
/// Web-Oberfläche, damit Kacheln ohne Signal sofort neu verbinden (spec.md › Edge Case Netzwerk/Standby).
/// </summary>
public sealed class PowerEvents : IDisposable
{
    private readonly FlyoutController _flyout;
    private readonly ILogger<PowerEvents> _logger;
    private bool _started;

    /// <summary>
    /// Erzeugt den Beobachter; er hört erst nach <see cref="Start"/> zu.
    /// </summary>
    /// <param name="flyout">Flyout, dessen WebView die Nachricht erhält.</param>
    /// <param name="logger">Logger.</param>
    public PowerEvents(FlyoutController flyout, ILogger<PowerEvents> logger)
    {
        _flyout = flyout;
        _logger = logger;
    }

    /// <summary>
    /// Meldet sich bei den Systemereignissen an.
    /// </summary>
    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
    }

    /// <summary>
    /// Löst <c>network.resume</c> aus, als wäre Netzwerk oder Rechner gerade zurückgekehrt.
    /// </summary>
    /// <param name="reason">Anlass für das Log.</param>
    public void Simulate(string reason) => Raise(reason);

    /// <inheritdoc />
    public void Dispose()
    {
        if (!_started)
        {
            return;
        }

        _started = false;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            Raise("Standby beendet");
        }
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable)
        {
            Raise("Netzwerk verfügbar");
        }
    }

    private void Raise(string reason)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => Raise(reason));
            return;
        }

        _logger.LogInformation("network.resume ({Reason})", reason);
        _flyout.SendNetworkResume();
    }
}
