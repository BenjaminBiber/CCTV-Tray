using System.Windows;
using System.Windows.Interop;
using CctvTray.App.Platform;
using Microsoft.Web.WebView2.Wpf;

namespace CctvTray.App.Flyout;

/// <summary>
/// Rahmenloses Flyout-Fenster ohne Taskleisten- und Alt+Tab-Eintrag (<c>WS_EX_TOOLWINDOW</c>) mit einer
/// WebView2, die die ganze Fläche füllt (research.md › R5). Position und Größe setzt
/// <see cref="FlyoutController"/> in physischen Pixeln.
/// </summary>
public partial class FlyoutWindow : Window
{
    /// <summary>Seite der Web-Oberfläche relativ zu <c>wwwroot</c>.</summary>
    public const string StartPage = "monitor.html";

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

    /// <summary>
    /// Erzeugt das Fensterhandle ohne Anzeigen und setzt <c>WS_EX_TOOLWINDOW</c>.
    /// </summary>
    /// <returns>Das Fensterhandle.</returns>
    public nint EnsureHandle()
    {
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlExStyle);
        var toolStyle = (style | NativeMethods.WsExToolWindow) & ~NativeMethods.WsExAppWindow;
        if (toolStyle != style)
        {
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlExStyle, toolStyle);
        }

        return hwnd;
    }
}
