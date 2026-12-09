using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Fenster „Bewegungen…“ (specs/003 US4, FR-209): Verlauf der Bewegungsereignisse. Doppelklick öffnet das Bild in
/// der Standard-Bildanzeige, „Ordner öffnen“ den Ereignisordner, „Alle löschen“ fragt vorher nach.
/// </summary>
public partial class MotionEventsWindow : Window
{
    private readonly MotionEventsViewModel _viewModel;

    /// <summary>Erzeugt das Fenster und lädt die Ereignisse.</summary>
    /// <param name="viewModel">Daten.</param>
    public MotionEventsWindow(MotionEventsViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        Loaded += async (_, _) => await _viewModel.LoadAsync();
    }

    private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement((ItemsControl)sender, source) is ListViewItem { DataContext: MotionEventRow row }
            && row.ImagePath is { } path
            && File.Exists(path))
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    }

    private void OnOpenFolder(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_viewModel.Folder);
        Process.Start(new ProcessStartInfo(_viewModel.Folder) { UseShellExecute = true });
    }

    private async void OnDeleteAll(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(
            this,
            "Alle Bewegungsereignisse und ihre Bilder löschen?",
            "Alle löschen",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes)
        {
            await _viewModel.DeleteAllAsync();
        }
    }
}
