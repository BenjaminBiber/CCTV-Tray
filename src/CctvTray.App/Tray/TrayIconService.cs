using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using CctvTray.App.Platform;
using CctvTray.Core.Placement;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace CctvTray.App.Tray;

/// <summary>
/// Tray-Icon mit Tooltip, Kontextmenü und Benachrichtigungen; das Icon folgt dem Windows-Theme.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private readonly ILogger<TrayIconService> _logger;
    private TaskbarIcon? _icon;
    private Action? _notificationClick;
    private string _toolTip = "CCTV Tray";
    private bool _live;

    /// <summary>
    /// Erzeugt den Dienst; das Icon erscheint erst mit <see cref="Show"/>.
    /// </summary>
    /// <param name="logger">Logger.</param>
    public TrayIconService(ILogger<TrayIconService> logger)
    {
        _logger = logger;
    }

    /// <summary>Linksklick auf das Tray-Icon.</summary>
    public event EventHandler? LeftClicked;

    /// <summary>Kontextmenü des Icons.</summary>
    public ContextMenu? ContextMenu { get; private set; }

    /// <summary>
    /// Erzeugt das Icon im Infobereich.
    /// </summary>
    /// <param name="menu">Kontextmenü für den Rechtsklick.</param>
    public void Show(ContextMenu menu)
    {
        ContextMenu = menu;
        if (_icon is not null)
        {
            return;
        }

        _icon = new TaskbarIcon
        {
            ToolTipText = _toolTip,
            ContextMenu = ContextMenu,
            NoLeftClickDelay = true,
        };
        _icon.TrayLeftMouseUp += (_, _) => LeftClicked?.Invoke(this, EventArgs.Empty);
        _icon.TrayBalloonTipClicked += (_, _) =>
        {
            var click = _notificationClick;
            _notificationClick = null;
            click?.Invoke();
        };
        ApplyThemeIcon();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        _icon.ForceCreate(enablesEfficiencyMode: false);
        _logger.LogInformation("Tray-Icon erstellt");
    }

    /// <summary>
    /// Ermittelt das Bildschirmrechteck des Icons in physischen Pixeln.
    /// </summary>
    /// <returns>Rechteck oder <c>null</c>, wenn das Icon fehlt oder im Überlauf-Bereich liegt.</returns>
    public PixelRect? TryGetIconRect()
    {
        if (_icon?.TrayIcon is not { } trayIcon)
        {
            return null;
        }

        return NotifyIconRect.TryGet(trayIcon.WindowHandle, 0, trayIcon.Id);
    }

    /// <summary>
    /// Setzt den Tooltip-Text.
    /// </summary>
    /// <param name="text">Neuer Text.</param>
    public void SetToolTip(string text)
    {
        if (_toolTip == text)
        {
            return;
        }

        _toolTip = text;
        _logger.LogInformation("Tooltip: {ToolTip}", text);
        if (_icon is not null)
        {
            _icon.ToolTipText = text;
        }
    }

    /// <summary>
    /// Schaltet zwischen normalem Icon und der Variante mit rotem Punkt (während des Sendens) um.
    /// </summary>
    /// <param name="live"><see langword="true"/> während der Sendung.</param>
    public void SetLive(bool live)
    {
        if (_live == live)
        {
            return;
        }

        _live = live;
        ApplyThemeIcon();
    }

    /// <summary>
    /// Zeigt eine Windows-Benachrichtigung.
    /// </summary>
    /// <param name="title">Titel.</param>
    /// <param name="text">Text.</param>
    /// <param name="onClick">Aktion beim Anklicken der Benachrichtigung.</param>
    public void ShowNotification(string title, string text, Action? onClick = null)
    {
        if (_icon is null)
        {
            return;
        }

        _notificationClick = onClick;
        _icon.ShowNotification(title, text, NotificationIcon.Info);
    }

    /// <summary>
    /// Ermittelt, ob die Taskleiste im hellen Modus ist.
    /// </summary>
    /// <returns><see langword="true"/> bei heller Taskleiste.</returns>
    public static bool IsTaskbarLight()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue("SystemUsesLightTheme") is int value && value != 0;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _icon?.Dispose();
        _icon = null;
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General)
        {
            Application.Current?.Dispatcher.BeginInvoke(ApplyThemeIcon);
        }
    }

    private void ApplyThemeIcon()
    {
        if (_icon is null)
        {
            return;
        }

        // Helle Taskleiste braucht das dunkle Icon und umgekehrt; beim Senden die Variante mit rotem Punkt.
        var name = (IsTaskbarLight() ? "tray-dark" : "tray-light") + (_live ? "-live" : "") + ".ico";
        _icon.IconSource = BitmapFrame.Create(new Uri($"pack://application:,,,/Assets/{name}"));
    }
}
