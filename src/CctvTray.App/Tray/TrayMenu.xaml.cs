using System.Windows;

namespace CctvTray.App.Tray;

/// <summary>
/// Kontextmenü des Tray-Icons in der Reihenfolge aus contracts/ui-contract.md › Kontextmenü
/// (ohne „Darstellung“). Die Einträge melden sich über Ereignisse; die Verdrahtung macht die App.
/// </summary>
public partial class TrayMenu
{
    private readonly Func<bool> _isAutostartEnabled;

    /// <summary>
    /// Erzeugt das Menü.
    /// </summary>
    /// <param name="isAutostartEnabled">Liest den Autostart-Zustand beim Öffnen des Menüs.</param>
    public TrayMenu(Func<bool> isAutostartEnabled)
    {
        _isAutostartEnabled = isAutostartEnabled;
        InitializeComponent();
    }

    /// <summary>„Monitor öffnen“.</summary>
    public event EventHandler? OpenRequested;

    /// <summary>„Kameras verwalten…“.</summary>
    public event EventHandler? CamerasRequested;

    /// <summary>„Einstellungen…“.</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>Häkchen „Autostart mit Windows“ umgeschaltet; Argument ist der neue Zustand.</summary>
    public event EventHandler<bool>? AutostartToggled;

    /// <summary>„Konfiguration öffnen“.</summary>
    public event EventHandler? OpenConfigRequested;

    /// <summary>„Konfiguration neu laden“.</summary>
    public event EventHandler? ReloadConfigRequested;

    /// <summary>„Nach Updates suchen“.</summary>
    public event EventHandler? UpdatesRequested;

    /// <summary>„Über CCTV Tray“.</summary>
    public event EventHandler? AboutRequested;

    /// <summary>„Beenden“.</summary>
    public event EventHandler? ExitRequested;

    /// <summary>Überschriften der Einträge in Menüreihenfolge, Trennlinien als <c>─</c>.</summary>
    public IEnumerable<string> Headers =>
        Items.Cast<object>().Select(item => item is System.Windows.Controls.MenuItem m ? (string)m.Header : "─");

    private void OnOpened(object sender, RoutedEventArgs e) => AutostartItem.IsChecked = _isAutostartEnabled();

    private void OnOpen(object sender, RoutedEventArgs e) => OpenRequested?.Invoke(this, EventArgs.Empty);

    private void OnCameras(object sender, RoutedEventArgs e) => CamerasRequested?.Invoke(this, EventArgs.Empty);

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);

    private void OnAutostart(object sender, RoutedEventArgs e) => AutostartToggled?.Invoke(this, AutostartItem.IsChecked);

    private void OnOpenConfig(object sender, RoutedEventArgs e) => OpenConfigRequested?.Invoke(this, EventArgs.Empty);

    private void OnReloadConfig(object sender, RoutedEventArgs e) => ReloadConfigRequested?.Invoke(this, EventArgs.Empty);

    private void OnUpdates(object sender, RoutedEventArgs e) => UpdatesRequested?.Invoke(this, EventArgs.Empty);

    private void OnAbout(object sender, RoutedEventArgs e) => AboutRequested?.Invoke(this, EventArgs.Empty);

    private void OnExit(object sender, RoutedEventArgs e) => ExitRequested?.Invoke(this, EventArgs.Empty);
}
