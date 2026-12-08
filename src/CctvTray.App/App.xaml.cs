using System.Windows;

namespace CctvTray.App;

/// <summary>
/// Platzhalter-Anwendung ohne Fenster; wird vom App-Grundgerüst ersetzt.
/// </summary>
public partial class App : Application
{
    /// <summary>
    /// Beendet die Anwendung sofort, solange es noch keine Oberfläche gibt.
    /// </summary>
    /// <param name="e">Startargumente.</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Shutdown();
    }
}
