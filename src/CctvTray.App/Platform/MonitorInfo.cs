using CctvTray.Core.Placement;

namespace CctvTray.App.Platform;

/// <summary>Monitor-, Arbeitsfläche und DPI-Faktor eines Monitors.</summary>
/// <param name="MonitorRect">Gesamtfläche (<c>rcMonitor</c>).</param>
/// <param name="WorkRect">Arbeitsfläche (<c>rcWork</c>).</param>
/// <param name="DpiScale">DPI-Faktor (1.0 = 96 DPI).</param>
internal sealed record MonitorInfo(PixelRect MonitorRect, PixelRect WorkRect, double DpiScale)
{
    /// <summary>Ermittelt den Monitor, der das Rechteck enthält bzw. ihm am nächsten liegt.</summary>
    public static unsafe MonitorInfo? FromRect(PixelRect rect)
    {
        var r = ToNative(rect);
        var monitor = NativeMethods.MonitorFromRect(&r, NativeMethods.MonitorDefaultToNearest);
        return FromHandle(monitor);
    }

    /// <summary>Liest Flächen und DPI für ein Monitor-Handle.</summary>
    public static unsafe MonitorInfo? FromHandle(nint monitor)
    {
        if (monitor == 0) return null;
        var info = new NativeMethods.MonitorInfoNative { CbSize = (uint)sizeof(NativeMethods.MonitorInfoNative) };
        if (NativeMethods.GetMonitorInfo(monitor, &info) == 0) return null;

        uint dpiX, dpiY;
        var scale = NativeMethods.GetDpiForMonitor(monitor, NativeMethods.MdtEffectiveDpi, &dpiX, &dpiY) == 0
            ? dpiX / 96.0
            : 1.0;
        return new MonitorInfo(FromNative(info.RcMonitor), FromNative(info.RcWork), scale);
    }

    internal static PixelRect FromNative(NativeMethods.Rect r) => new(r.Left, r.Top, r.Right, r.Bottom);

    internal static NativeMethods.Rect ToNative(PixelRect r) =>
        new() { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };
}
