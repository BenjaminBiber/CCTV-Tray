using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Navigation;

namespace CctvTray.App.Dialogs;

/// <summary>Fenster „Über CCTV Tray“: Version, Lizenzen der Drittkomponenten und Link zum Repository.</summary>
public partial class AboutWindow : Window
{
    /// <summary>
    /// Erzeugt das Fenster.
    /// </summary>
    public AboutWindow()
    {
        InitializeComponent();
        var assembly = typeof(AboutWindow).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString() ?? "?";
        VersionText.Text = $"Version {version.Split('+')[0]}";
    }

    private void OnRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
