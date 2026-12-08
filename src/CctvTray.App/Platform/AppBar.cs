using CctvTray.Core.Placement;

namespace CctvTray.App.Platform;

/// <summary>Zugriff auf die Hauptaufgabenleiste über <c>SHAppBarMessage</c>.</summary>
internal static class AppBar
{
    /// <summary>Rechteck der Hauptaufgabenleiste oder <c>null</c>.</summary>
    public static unsafe PixelRect? TryGetTaskbarRect()
    {
        var data = new NativeMethods.AppBarData { CbSize = (uint)sizeof(NativeMethods.AppBarData) };
        if (NativeMethods.SHAppBarMessage(NativeMethods.AbmGetTaskbarPos, &data) == 0) return null;
        return MonitorInfo.FromNative(data.Rc);
    }

    /// <summary>Ob die Taskleiste automatisch ausgeblendet wird.</summary>
    public static unsafe bool IsAutoHide()
    {
        var data = new NativeMethods.AppBarData { CbSize = (uint)sizeof(NativeMethods.AppBarData) };
        var state = (nint)NativeMethods.SHAppBarMessage(NativeMethods.AbmGetState, &data);
        return (state & NativeMethods.AbsAutoHide) != 0;
    }
}
