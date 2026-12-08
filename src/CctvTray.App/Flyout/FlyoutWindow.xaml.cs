using System.Windows;
using System.Windows.Interop;
using CctvTray.App.Platform;
using CctvTray.Core.Placement;
using Microsoft.Web.WebView2.Wpf;

namespace CctvTray.App.Flyout;

/// <summary>
/// Rahmenloses Flyout-Fenster ohne Taskleisten- und Alt+Tab-Eintrag (<c>WS_EX_TOOLWINDOW</c>) mit einer
/// WebView2, die die ganze Fläche füllt (research.md › R5). Position und Größe setzt
/// <see cref="FlyoutController"/> in physischen Pixeln. Oben und links liegt ein schmaler Griffrand, an dem
/// das Fenster im Format 16:9 bei verankerter rechter unterer Ecke gezogen wird (FR-006).
/// </summary>
public partial class FlyoutWindow : Window
{
    /// <summary>Seite der Web-Oberfläche relativ zu <c>wwwroot</c>.</summary>
    public const string StartPage = "monitor.html";

    /// <summary>Breite des Griffrands oben und links in DIP (entspricht Rahmen + Innenabstand im XAML).</summary>
    private const double GripDip = 6;

    private nint _hwnd;
    private PixelRect? _sizingAnchor;

    /// <summary>
    /// Erzeugt das Fenster; die WebView wird erst durch <see cref="FlyoutController"/> initialisiert.
    /// </summary>
    public FlyoutWindow()
    {
        InitializeComponent();
        Browser.DefaultBackgroundColor = System.Drawing.Color.Black;
    }

    /// <summary>Die WebView im Fenster.</summary>
    public WebView2 WebView => Browser;

    /// <summary>Ein Ziehen (oder <see cref="ResizeTo"/>) ist beendet; Argument ist die Breite in DIP.</summary>
    public event EventHandler<double>? ResizeCompleted;

    /// <summary>Windows meldet einen neuen DPI-Faktor für das Fenster (<c>WM_DPICHANGED</c>).</summary>
    public event EventHandler? DpiChangedNative;

    /// <summary>
    /// Erzeugt das Fensterhandle ohne Anzeigen, setzt <c>WS_EX_TOOLWINDOW</c> und hängt die Fensterprozedur ein.
    /// </summary>
    /// <returns>Das Fensterhandle.</returns>
    public nint EnsureHandle()
    {
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        if (_hwnd == hwnd)
        {
            return hwnd;
        }

        _hwnd = hwnd;
        var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlExStyle);
        var toolStyle = (style | NativeMethods.WsExToolWindow) & ~NativeMethods.WsExAppWindow;
        if (toolStyle != style)
        {
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlExStyle, toolStyle);
        }

        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
        return hwnd;
    }

    /// <summary>
    /// Setzt eine neue Breite über dieselbe Begrenzung wie beim Ziehen und meldet das Ende wie nach dem
    /// Loslassen (Debug-Prüfung <c>--dev-resize</c>).
    /// </summary>
    /// <param name="widthDip">Gewünschte Breite in DIP.</param>
    public void ResizeTo(double widthDip)
    {
        var current = GetRect();
        var monitor = CurrentMonitor();
        var dpi = monitor?.DpiScale ?? 1.0;
        var rect = FlyoutSizing.Resize(current, widthDip * dpi, dpi, monitor?.WorkRect ?? current);
        NativeMethods.SetWindowPos(
            _hwnd, 0, rect.Left, rect.Top, rect.Width, rect.Height,
            NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);
        ResizeCompleted?.Invoke(this, rect.Width / dpi);
    }

    private unsafe nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        switch (msg)
        {
            case NativeMethods.WmNcHitTest:
            {
                var hit = HitTest(lParam);
                if (hit != 0)
                {
                    handled = true;
                    return hit;
                }

                break;
            }

            case NativeMethods.WmSizing:
            {
                SizingEdge? edge = (int)wParam switch
                {
                    NativeMethods.WmszLeft => SizingEdge.Left,
                    NativeMethods.WmszTop => SizingEdge.Top,
                    NativeMethods.WmszTopLeft => SizingEdge.TopLeft,
                    _ => null,
                };
                var native = (NativeMethods.Rect*)lParam;
                var anchor = _sizingAnchor ??= GetRect();
                var monitor = CurrentMonitor();
                var proposed = MonitorInfo.FromNative(*native);
                var rect = edge is { } e
                    ? FlyoutSizing.Constrain(proposed, anchor, e, monitor?.DpiScale ?? 1.0, monitor?.WorkRect ?? anchor)
                    : anchor;
                *native = MonitorInfo.ToNative(rect);
                handled = true;
                return 1;
            }

            case NativeMethods.WmExitSizeMove:
                if (_sizingAnchor is not null)
                {
                    _sizingAnchor = null;
                    var dpi = CurrentMonitor()?.DpiScale ?? 1.0;
                    ResizeCompleted?.Invoke(this, GetRect().Width / dpi);
                }

                break;

            case NativeMethods.WmDpiChanged:
                DpiChangedNative?.Invoke(this, EventArgs.Empty);
                break;
        }

        return 0;
    }

    /// <summary>Nur obere Kante, linke Kante und obere linke Ecke sind Griffe.</summary>
    private nint HitTest(nint lParam)
    {
        var x = (short)(lParam.ToInt64() & 0xFFFF);
        var y = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
        var rect = GetRect();
        var grip = (int)Math.Ceiling(GripDip * (CurrentMonitor()?.DpiScale ?? 1.0));
        var left = x >= rect.Left && x < rect.Left + grip;
        var top = y >= rect.Top && y < rect.Top + grip;
        return (left, top) switch
        {
            (true, true) => NativeMethods.HtTopLeft,
            (true, false) => NativeMethods.HtLeft,
            (false, true) => NativeMethods.HtTop,
            _ => 0,
        };
    }

    private MonitorInfo? CurrentMonitor() =>
        MonitorInfo.FromHandle(NativeMethods.MonitorFromWindow(_hwnd, NativeMethods.MonitorDefaultToNearest));

    private unsafe PixelRect GetRect()
    {
        NativeMethods.Rect rect;
        return NativeMethods.GetWindowRect(_hwnd, &rect) != 0 ? MonitorInfo.FromNative(rect) : default;
    }
}
