using CctvTray.Core.Placement;

namespace CctvTray.App.Platform;

/// <summary>Ermittelt das Bildschirmrechteck eines Tray-Icons.</summary>
internal static class NotifyIconRect
{
    /// <summary>Rechteck des Icons oder <c>null</c>, wenn es nicht ermittelbar ist (z. B. im Überlauf-Bereich).</summary>
    /// <param name="hWnd">Fenster, dem das Icon gehört.</param>
    /// <param name="id">Icon-ID.</param>
    /// <param name="guid">Icon-GUID oder <see cref="Guid.Empty"/>.</param>
    public static unsafe PixelRect? TryGet(nint hWnd, uint id, Guid guid)
    {
        var identifier = new NativeMethods.NotifyIconIdentifier
        {
            CbSize = (uint)sizeof(NativeMethods.NotifyIconIdentifier),
            HWnd = hWnd,
            UId = id,
            GuidItem = guid,
        };
        NativeMethods.Rect rect;
        if (NativeMethods.Shell_NotifyIconGetRect(&identifier, &rect) != 0) return null;
        var result = MonitorInfo.FromNative(rect);
        return result.Width > 0 && result.Height > 0 ? result : null;
    }
}
