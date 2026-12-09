using System.Windows;
using CctvTray.Core.Settings;

namespace CctvTray.App.Tray;

/// <summary>
/// Kontextmenü des Tray-Icons in der Reihenfolge aus contracts/ui-contract.md › Kontextmenü.
/// Die Einträge melden sich über Ereignisse; die Verdrahtung macht die App.
/// </summary>
public partial class TrayMenu
{
    private readonly Func<bool> _isAutostartEnabled;
    private readonly Func<AppearanceSettings> _getAppearance;

    /// <summary>
    /// Erzeugt das Menü.
    /// </summary>
    /// <param name="isAutostartEnabled">Liest den Autostart-Zustand beim Öffnen des Menüs.</param>
    /// <param name="getAppearance">Liest die aktuelle Darstellung beim Öffnen des Menüs und bei jeder Änderung.</param>
    public TrayMenu(Func<bool> isAutostartEnabled, Func<AppearanceSettings> getAppearance)
    {
        _isAutostartEnabled = isAutostartEnabled;
        _getAppearance = getAppearance;
        InitializeComponent();
    }

    /// <summary>Farb-Look oder ein Effekt umgeschaltet; Argument ist die neue Darstellung.</summary>
    public event EventHandler<AppearanceSettings>? AppearanceChanged;

    /// <summary>„Monitor öffnen“.</summary>
    public event EventHandler? OpenRequested;

    /// <summary>„Kameras verwalten…“.</summary>
    public event EventHandler? CamerasRequested;

    /// <summary>„Meine Kamera streamen…“.</summary>
    public event EventHandler? StreamRequested;

    /// <summary>„Senden stoppen“ (nur während des Sendens sichtbar).</summary>
    public event EventHandler? StopStreamRequested;

    /// <summary>„Stream-Link kopieren“ (nur während des Sendens sichtbar).</summary>
    public event EventHandler? CopyLinkRequested;

    /// <summary>„Einstellungen…“.</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>Häkchen „Autostart mit Windows“ umgeschaltet; Argument ist der neue Zustand.</summary>
    public event EventHandler<bool>? AutostartToggled;

    /// <summary>Häkchen „Bewegungserkennung“ umgeschaltet; Argument ist der neue Zustand.</summary>
    public event EventHandler<bool>? MotionToggled;

    /// <summary>„Bewegungen…“.</summary>
    public event EventHandler? MotionEventsRequested;

    /// <summary>Liest den Schalter „Bewegungserkennung“ beim Öffnen des Menüs; ohne Setzen bleibt er sichtbar aus.</summary>
    public Func<bool>? IsMotionEnabled { get; set; }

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

    /// <summary>Überschriften der sichtbaren Einträge in Menüreihenfolge, Trennlinien als <c>─</c>.</summary>
    public IEnumerable<string> Headers =>
        Items.Cast<object>()
            .Where(item => item is not UIElement { Visibility: Visibility.Collapsed })
            .Select(item => item is System.Windows.Controls.MenuItem m ? (string)m.Header : "─");

    /// <summary>
    /// Zeigt während des Sendens „Senden stoppen“ und „Stream-Link kopieren“ statt „Meine Kamera streamen…“.
    /// </summary>
    /// <param name="live"><see langword="true"/> während der Sendung.</param>
    public void SetStreaming(bool live)
    {
        StreamItem.Visibility = live ? Visibility.Collapsed : Visibility.Visible;
        StopStreamItem.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
        CopyLinkItem.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
    }

#if DEBUG
    /// <summary>
    /// Nur für Screenshots: zeigt „Nach Updates suchen“ deaktiviert und „Autostart mit Windows“ abgehakt,
    /// um gedimmten Zustand und Häkchen neben einem Icon abzubilden.
    /// </summary>
    /// <param name="enabled"><c>true</c> setzt die Vorschau-Zustände, <c>false</c> stellt den echten Zustand wieder her.</param>
    public void SetStatePreview(bool enabled)
    {
        UpdatesItem.IsEnabled = !enabled;
        AutostartItem.IsChecked = enabled || _isAutostartEnabled();
    }

    /// <summary>Nur für Screenshots: öffnet „Darstellung“ und darin „Farb-Look“.</summary>
    public void OpenAppearanceSubmenus()
    {
        AppearanceItem.IsSubmenuOpen = true;
        AppearanceItem.UpdateLayout();
        LookItem.IsSubmenuOpen = true;
    }

    /// <summary>Nur für Screenshots: Inhalte der offenen Untermenü-Popups.</summary>
    /// <returns>Name und Inhalt je Untermenü.</returns>
    public IEnumerable<(string Name, FrameworkElement Panel)> SubmenuPanels()
    {
        foreach (var (name, item) in new[] { ("darstellung", AppearanceItem), ("farblook", LookItem) })
        {
            if (item.Template.FindName("PART_Popup", item) is System.Windows.Controls.Primitives.Popup { Child: FrameworkElement panel })
            {
                yield return (name, panel);
            }
        }
    }
#endif

    private void OnOpened(object sender, RoutedEventArgs e)
    {
        AutostartItem.IsChecked = _isAutostartEnabled();
        MotionItem.IsChecked = IsMotionEnabled?.Invoke() ?? false;
        ShowAppearance(_getAppearance());
    }

    private void OnMotion(object sender, RoutedEventArgs e) => MotionToggled?.Invoke(this, MotionItem.IsChecked);

    private void ShowAppearance(AppearanceSettings appearance)
    {
        // WPF kennt keine Radio-MenuItems: genau ein Look-Eintrag trägt das Häkchen.
        LookOriginalItem.IsChecked = appearance.ColorLook == ColorLook.Original;
        LookBlackWhiteItem.IsChecked = appearance.ColorLook == ColorLook.BlackWhite;
        LookPhosphorGreenItem.IsChecked = appearance.ColorLook == ColorLook.PhosphorGreen;
        OsdItem.IsChecked = appearance.Osd;
        ScanlinesItem.IsChecked = appearance.Scanlines;
        CurvatureItem.IsChecked = appearance.Curvature;
        FlickerItem.IsChecked = appearance.Flicker;
    }

    private void OnLook(object sender, RoutedEventArgs e)
    {
        var look = Enum.Parse<ColorLook>((string)((System.Windows.Controls.MenuItem)sender).Tag);
        PublishAppearance(_getAppearance() with { ColorLook = look });
    }

    private void OnEffect(object sender, RoutedEventArgs e) =>
        PublishAppearance(_getAppearance() with
        {
            Osd = OsdItem.IsChecked,
            Scanlines = ScanlinesItem.IsChecked,
            Curvature = CurvatureItem.IsChecked,
            Flicker = FlickerItem.IsChecked,
        });

    private void PublishAppearance(AppearanceSettings appearance)
    {
        ShowAppearance(appearance);
        AppearanceChanged?.Invoke(this, appearance);
    }

    private void OnOpen(object sender, RoutedEventArgs e) => OpenRequested?.Invoke(this, EventArgs.Empty);

    private void OnCameras(object sender, RoutedEventArgs e) => CamerasRequested?.Invoke(this, EventArgs.Empty);

    private void OnStream(object sender, RoutedEventArgs e) => StreamRequested?.Invoke(this, EventArgs.Empty);

    private void OnStopStream(object sender, RoutedEventArgs e) => StopStreamRequested?.Invoke(this, EventArgs.Empty);

    private void OnCopyLink(object sender, RoutedEventArgs e) => CopyLinkRequested?.Invoke(this, EventArgs.Empty);

    private void OnMotionEvents(object sender, RoutedEventArgs e) => MotionEventsRequested?.Invoke(this, EventArgs.Empty);

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);

    private void OnAutostart(object sender, RoutedEventArgs e) => AutostartToggled?.Invoke(this, AutostartItem.IsChecked);

    private void OnOpenConfig(object sender, RoutedEventArgs e) => OpenConfigRequested?.Invoke(this, EventArgs.Empty);

    private void OnReloadConfig(object sender, RoutedEventArgs e) => ReloadConfigRequested?.Invoke(this, EventArgs.Empty);

    private void OnUpdates(object sender, RoutedEventArgs e) => UpdatesRequested?.Invoke(this, EventArgs.Empty);

    private void OnAbout(object sender, RoutedEventArgs e) => AboutRequested?.Invoke(this, EventArgs.Empty);

    private void OnExit(object sender, RoutedEventArgs e) => ExitRequested?.Invoke(this, EventArgs.Empty);
}
