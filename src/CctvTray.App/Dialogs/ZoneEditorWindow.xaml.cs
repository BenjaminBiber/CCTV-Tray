using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using CctvTray.Core.Motion;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Zonen-Editor (specs/003 US3, contracts/ui-contract.md › Zonen-Editor): Rechtecke auf dem Standbild aufziehen,
/// verschieben, an den Ecken in der Größe ändern und löschen (Entf, Kontextmenü). Die Geometrie rechnet
/// <see cref="ZoneGeometry"/>; gespeichert wird relativ 0–1 erst mit „Übernehmen“.
/// </summary>
public partial class ZoneEditorWindow : Window
{
    private const double HandleSize = 8;

    private readonly ZoneEditorViewModel _viewModel;
    private readonly CancellationTokenSource _closing = new();
    private int _selected = -1;
    private ZoneHandle? _dragHandle;
    private bool _drawing;
    private Point _dragStart;
    private ZoneRect _dragOrigin;
    private ZoneRect? _draft;

    /// <summary>Erzeugt den Editor und lädt das Standbild.</summary>
    /// <param name="viewModel">Daten des Editors.</param>
    public ZoneEditorWindow(ZoneEditorViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        viewModel.PropertyChanged += OnViewModelChanged;
        viewModel.Zones.CollectionChanged += (_, _) => Redraw();
        PreviewKeyDown += OnKeyDown;
        Loaded += async (_, _) =>
        {
            Redraw();
            Surface.Focus();
            await _viewModel.LoadAsync(_closing.Token).ConfigureAwait(true);
            if (DevDrag is { } spec && _viewModel.Image is not null)
            {
                RunDevDrag(spec);
            }
        };
        Closed += (_, _) =>
        {
            _closing.Cancel();
            _closing.Dispose();
        };
    }

    /// <summary>
    /// Debug-Argument <c>--dev-zone-drag x0,y0,x1,y1</c> (relativ): Nach dem Laden des Standbilds wird ein Rechteck
    /// über dieselbe Logik wie mit der Maus aufgezogen (für tools/verify-motion-zones.ps1).
    /// </summary>
    public static string? DevDrag { get; set; }

    private double ImageWidth => Stage.Width;

    private double ImageHeight => Stage.Height;

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ZoneEditorViewModel.Image) && _viewModel.Image is { PixelWidth: > 0 } image)
        {
            // Seitenverhältnis des Bilds; die Zonen sind relativ und passen sich an.
            Stage.Height = Math.Round(Math.Clamp(Stage.Width * image.PixelHeight / image.PixelWidth, 180, 640));
            Redraw();
        }
    }

    private List<ZoneRect> PixelZones() =>
        [.. _viewModel.Zones.Select(z => ZoneGeometry.ToPixels(z, ImageWidth, ImageHeight))];

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        Surface.Focus();
        Press(e.GetPosition(Surface));
        Surface.CaptureMouse();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!Surface.IsMouseCaptured)
        {
            UpdateCursor(e.GetPosition(Surface));
            return;
        }

        DragTo(e.GetPosition(Surface));
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        Release();
        Surface.ReleaseMouseCapture();
    }

    private void RunDevDrag(string spec)
    {
        var v = spec.Split(',').Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        if (v.Length != 4)
        {
            return;
        }

        var from = new Point(v[0] * ImageWidth, v[1] * ImageHeight);
        var to = new Point(v[2] * ImageWidth, v[3] * ImageHeight);
        Press(from);
        for (var i = 1; i <= 8; i++)
        {
            DragTo(new Point(from.X + ((to.X - from.X) * i / 8), from.Y + ((to.Y - from.Y) * i / 8)));
        }

        Release();
    }

    private void Press(Point p)
    {
        var hit = ZoneGeometry.HitTest(PixelZones(), p.X, p.Y, HandleSize);
        _dragStart = p;
        if (hit is { } h)
        {
            _selected = h.Index;
            _dragHandle = h.Handle;
            _dragOrigin = PixelZones()[h.Index];
        }
        else if (_viewModel.CanAdd)
        {
            _selected = -1;
            _drawing = true;
            _draft = ZoneGeometry.FromDrag(p.X, p.Y, p.X, p.Y, ImageWidth, ImageHeight);
        }
        else
        {
            _selected = -1;
        }

        Redraw();
    }

    private void DragTo(Point p)
    {
        if (_drawing)
        {
            _draft = ZoneGeometry.FromDrag(_dragStart.X, _dragStart.Y, p.X, p.Y, ImageWidth, ImageHeight);
        }
        else if (_dragHandle is { } handle && _selected >= 0)
        {
            var rect = handle == ZoneHandle.Move
                ? ZoneGeometry.Move(_dragOrigin, p.X - _dragStart.X, p.Y - _dragStart.Y, ImageWidth, ImageHeight)
                : ZoneGeometry.Resize(_dragOrigin, handle, p.X, p.Y, ImageWidth, ImageHeight);
            _viewModel.Zones[_selected] = ZoneGeometry.ToRelative(rect, ImageWidth, ImageHeight);
            return;
        }

        Redraw();
    }

    private void Release()
    {
        if (_drawing && _draft is { } draft && ZoneGeometry.IsLargeEnough(draft, ImageWidth, ImageHeight) && _viewModel.CanAdd)
        {
            _viewModel.Zones.Add(ZoneGeometry.ToRelative(draft, ImageWidth, ImageHeight));
            _selected = _viewModel.Zones.Count - 1;
        }

        EndDrag();
        Redraw();
    }

    private void OnLostCapture(object sender, MouseEventArgs e)
    {
        if (_drawing || _dragHandle is not null)
        {
            EndDrag();
            Redraw();
        }
    }

    private void EndDrag()
    {
        _drawing = false;
        _draft = null;
        _dragHandle = null;
    }

    private void OnRightMouseDown(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(Surface);
        var hit = ZoneGeometry.HitTest(PixelZones(), p.X, p.Y, HandleSize);
        _selected = hit?.Index ?? -1;
        ZoneMenu.IsEnabled = _selected >= 0;
        Redraw();
    }

    private void OnDeleteZone(object sender, RoutedEventArgs e) => DeleteSelected();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && _selected >= 0)
        {
            DeleteSelected();
            e.Handled = true;
        }
    }

    private void DeleteSelected()
    {
        if (_selected < 0 || _selected >= _viewModel.Zones.Count)
        {
            return;
        }

        _viewModel.Zones.RemoveAt(_selected);
        _selected = _viewModel.Zones.Count - 1;
        Redraw();
    }

    private void UpdateCursor(Point p)
    {
        Surface.Cursor = ZoneGeometry.HitTest(PixelZones(), p.X, p.Y, HandleSize)?.Handle switch
        {
            ZoneHandle.Move => Cursors.SizeAll,
            ZoneHandle.TopLeft or ZoneHandle.BottomRight => Cursors.SizeNWSE,
            ZoneHandle.TopRight or ZoneHandle.BottomLeft => Cursors.SizeNESW,
            _ => _viewModel.CanAdd ? Cursors.Cross : Cursors.Arrow,
        };
    }

    private void OnRetry(object sender, RoutedEventArgs e) => _ = _viewModel.LoadAsync(_closing.Token);

    private void OnApply(object sender, RoutedEventArgs e)
    {
        _viewModel.Apply();
        DialogResult = true;
    }

    private void Redraw()
    {
        Surface.Children.Clear();
        var accent = (Brush)FindResource("Retro.Accent");
        var fill = (Brush)FindResource("Retro.AccentDim");
        var font = (FontFamily)FindResource("Retro.HeadingFont");
        var zones = PixelZones();
        for (var i = 0; i < zones.Count; i++)
        {
            var selected = i == _selected;
            AddRect(zones[i], fill, accent, selected ? 2 : 1, selected ? null : new DoubleCollection([4, 3]));
            var label = new TextBlock
            {
                Text = $"ZONE {i + 1}",
                FontFamily = font,
                FontSize = 18,
                Foreground = accent,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(label, zones[i].X + 4);
            Canvas.SetTop(label, zones[i].Y + 1);
            Surface.Children.Add(label);
            if (selected)
            {
                foreach (var (x, y) in new[] { (zones[i].X, zones[i].Y), (zones[i].Right, zones[i].Y), (zones[i].X, zones[i].Bottom), (zones[i].Right, zones[i].Bottom) })
                {
                    AddRect(new ZoneRect(x - (HandleSize / 2), y - (HandleSize / 2), HandleSize, HandleSize), accent, accent, 0, null);
                }
            }
        }

        if (_draft is { } draft)
        {
            AddRect(draft, fill, accent, 1, new DoubleCollection([2, 2]));
        }
    }

    private void AddRect(ZoneRect rect, Brush fill, Brush stroke, double thickness, DoubleCollection? dashes)
    {
        var shape = new Rectangle
        {
            Width = Math.Max(0, rect.Width),
            Height = Math.Max(0, rect.Height),
            Fill = fill,
            Stroke = stroke,
            StrokeThickness = thickness,
            StrokeDashArray = dashes,
            IsHitTestVisible = false,
        };
        Canvas.SetLeft(shape, rect.X);
        Canvas.SetTop(shape, rect.Y);
        Surface.Children.Add(shape);
    }
}
