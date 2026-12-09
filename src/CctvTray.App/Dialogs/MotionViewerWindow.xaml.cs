using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using CctvTray.App.Platform;
using CctvTray.Core.Motion;
using Microsoft.Win32;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Vollbild-Ansicht einer Aufnahme (specs/003 FR-213): randlos auf dem Monitor des Besitzerfensters, Clip stumm in
/// Schleife (ohne Clip das Standbild), roter Rahmen aus der Spur, Fortschrittsleiste und Tasten
/// ←/→ (blättern), Leertaste (Pause), B (Rahmen), Entf (löschen), S (speichern), Esc (schließen).
/// </summary>
public partial class MotionViewerWindow : Window
{
    private static readonly TimeSpan CursorHideDelay = TimeSpan.FromSeconds(2);

    private readonly MotionViewerViewModel _viewModel;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DispatcherTimer _cursorTimer = new() { Interval = CursorHideDelay };
    private bool _paused;
    private bool _hasClip;

    /// <summary>Erzeugt das Fenster.</summary>
    /// <param name="viewModel">Daten.</param>
    public MotionViewerWindow(MotionViewerViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        _tick.Tick += (_, _) => UpdatePosition();
        _cursorTimer.Tick += (_, _) =>
        {
            _cursorTimer.Stop();
            Cursor = Cursors.None;
        };
        SourceInitialized += (_, _) => FillOwnerMonitor();
        Loaded += async (_, _) =>
        {
            FillOwnerMonitor();
            await ShowCurrentAsync();
            _cursorTimer.Start();
        };
        Closed += (_, _) =>
        {
            _tick.Stop();
            _cursorTimer.Stop();
            Player.Close();
        };
        PreviewKeyDown += OnPreviewKeyDown;
        MouseMove += (_, _) =>
        {
            Cursor = null;
            _cursorTimer.Stop();
            _cursorTimer.Start();
        };
    }

    // Ganzer Monitor des Besitzerfensters in physischen Pixeln; so stimmt die Größe auch bei abweichender DPI.
    private void FillOwnerMonitor()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var ownerHwnd = Owner is null ? hwnd : new WindowInteropHelper(Owner).Handle;
        if (hwnd == 0
            || MonitorInfo.FromHandle(NativeMethods.MonitorFromWindow(ownerHwnd, NativeMethods.MonitorDefaultToNearest)) is not { } monitor)
        {
            return;
        }

        var r = monitor.MonitorRect;
        NativeMethods.SetWindowPos(hwnd, 0, r.Left, r.Top, r.Width, r.Height, NativeMethods.SwpNoZOrder);
    }

    private async Task ShowCurrentAsync()
    {
        _tick.Stop();
        Player.Close();
        Player.Source = null;
        Box.Visibility = Visibility.Collapsed;
        ProgressFill.Width = 0;
        await _viewModel.LoadTrackAsync();

        Still.Source = _viewModel.ImagePath is { } image ? MotionEventRow.LoadImage(image, 0) : null;
        if (Still.Source is System.Windows.Media.Imaging.BitmapSource still)
        {
            Stage.Width = still.PixelWidth;
            Stage.Height = still.PixelHeight;
        }

        _hasClip = _viewModel.ClipPath is not null;
        Player.Visibility = _hasClip ? Visibility.Visible : Visibility.Collapsed;
        Progress.Visibility = _hasClip ? Visibility.Visible : Visibility.Collapsed;
        if (_hasClip)
        {
            Player.Source = new Uri(_viewModel.ClipPath!);
            Player.Play();
            if (_paused)
            {
                Player.Pause();
            }

            _tick.Start();
        }

        UpdateBox(TimeSpan.Zero);
    }

    private void OnMediaOpened(object sender, RoutedEventArgs e)
    {
        if (Player.NaturalVideoWidth > 0 && Player.NaturalVideoHeight > 0)
        {
            Stage.Width = Player.NaturalVideoWidth;
            Stage.Height = Player.NaturalVideoHeight;
        }

        // Standbild bleibt als Hintergrund, bis das erste Bild des Clips da ist; danach verdeckt der Clip es.
        UpdatePosition();
    }

    private void OnMediaEnded(object sender, RoutedEventArgs e)
    {
        Player.Position = TimeSpan.Zero;
        Player.Play();
    }

    private void OnMediaFailed(object? sender, ExceptionRoutedEventArgs e)
    {
        // Clip nicht abspielbar: Standbild bleibt sichtbar, Rahmen ohne Zeitbezug.
        _hasClip = false;
        _tick.Stop();
        Player.Visibility = Visibility.Collapsed;
        Progress.Visibility = Visibility.Collapsed;
        UpdateBox(TimeSpan.Zero);
    }

    private void UpdatePosition()
    {
        var position = Player.Position;
        if (Player.NaturalDuration.HasTimeSpan && Player.NaturalDuration.TimeSpan > TimeSpan.Zero)
        {
            var ratio = Math.Clamp(position / Player.NaturalDuration.TimeSpan, 0, 1);
            ProgressFill.Width = Progress.ActualWidth * ratio;
        }

        UpdateBox(position);
    }

    private void UpdateBox(TimeSpan position)
    {
        // Ohne Clip zeigt das Standbild den Bereich zum Bildzeitpunkt; dafür steht der erste Spurpunkt.
        var box = !MotionViewerViewModel.ShowBoxSession ? null
            : _hasClip ? TrackInterpolator.BoxAt(_viewModel.Track, position)
            : _viewModel.Track.Count > 0 ? TrackInterpolator.BoxAt(_viewModel.Track, TimeSpan.FromMilliseconds(_viewModel.Track[0].OffsetMs))
            : null;
        if (box is not { } b)
        {
            Box.Visibility = Visibility.Collapsed;
            return;
        }

        Box.StrokeThickness = Math.Max(2, Stage.Width / 320);
        Canvas.SetLeft(Box, b.X * Stage.Width);
        Canvas.SetTop(Box, b.Y * Stage.Height);
        Box.Width = Math.Max(1, b.Width * Stage.Width);
        Box.Height = Math.Max(1, b.Height * Stage.Height);
        Box.Visibility = Visibility.Visible;
    }

    private void OnProgressClick(object sender, MouseButtonEventArgs e)
    {
        if (!_hasClip || !Player.NaturalDuration.HasTimeSpan || Progress.ActualWidth <= 0)
        {
            return;
        }

        var ratio = Math.Clamp(e.GetPosition(Progress).X / Progress.ActualWidth, 0, 1);
        Player.Position = Player.NaturalDuration.TimeSpan * ratio;
        UpdatePosition();
        e.Handled = true;
    }

    private async void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (ConfirmPanel.Visibility == Visibility.Visible)
        {
            switch (e.Key)
            {
                case Key.J or Key.Enter:
                    e.Handled = true;
                    await DeleteAsync();
                    break;
                case Key.N or Key.Escape:
                    e.Handled = true;
                    ConfirmPanel.Visibility = Visibility.Collapsed;
                    break;
            }

            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                e.Handled = true;
                Close();
                break;
            case Key.Right or Key.Left:
                e.Handled = true;
                if (_viewModel.Move(forward: e.Key == Key.Right))
                {
                    await ShowCurrentAsync();
                }

                break;
            case Key.Space:
                e.Handled = true;
                TogglePause();
                break;
            case Key.B:
                e.Handled = true;
                MotionViewerViewModel.ShowBoxSession = !MotionViewerViewModel.ShowBoxSession;
                UpdateBox(Player.Position);
                break;
            case Key.Delete:
                e.Handled = true;
                ConfirmPanel.Visibility = Visibility.Visible;
                break;
            case Key.S:
                e.Handled = true;
                await SaveAsync();
                break;
        }
    }

    private void TogglePause()
    {
        if (!_hasClip)
        {
            return;
        }

        _paused = !_paused;
        if (_paused)
        {
            Player.Pause();
        }
        else
        {
            Player.Play();
        }

        PausedText.Visibility = _paused ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnConfirmDelete(object sender, RoutedEventArgs e) => _ = DeleteAsync();

    private void OnCancelDelete(object sender, RoutedEventArgs e) => ConfirmPanel.Visibility = Visibility.Collapsed;

    private async Task DeleteAsync()
    {
        ConfirmPanel.Visibility = Visibility.Collapsed;

        // Clip freigeben, sonst bleibt die Datei vom MediaElement gesperrt.
        _tick.Stop();
        Player.Close();
        Player.Source = null;
        if (await _viewModel.DeleteCurrentAsync())
        {
            await ShowCurrentAsync();
        }
        else
        {
            Close();
        }
    }

    private async Task SaveAsync()
    {
        var hasClip = _viewModel.ClipPath is not null;
        var dialog = new SaveFileDialog
        {
            Title = "Aufnahme speichern",
            FileName = _viewModel.SuggestedName,
            DefaultExt = hasClip ? ".mp4" : ".jpg",
            Filter = hasClip ? "MP4-Video und JPEG-Bild|*.mp4" : "JPEG-Bild|*.jpg",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            AddExtension = true,
        };

        // Der Dialog muss über dem Vollbild liegen.
        Topmost = false;
        try
        {
            if (dialog.ShowDialog(this) == true)
            {
                await _viewModel.SaveAsync(dialog.FileName);
            }
        }
        catch (IOException ex)
        {
            MessageBox.Show(this, $"Speichern fehlgeschlagen: {ex.Message}", "Aufnahme speichern",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            Topmost = true;
            Activate();
        }
    }
}
