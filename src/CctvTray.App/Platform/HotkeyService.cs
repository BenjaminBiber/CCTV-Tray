using System.Runtime.InteropServices;
using System.Windows.Interop;
using CctvTray.Core.Input;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Platform;

/// <summary>
/// Registriert den globalen Hotkey (FR-043) per <c>RegisterHotKey</c> auf einem Nur-Nachrichten-Fenster
/// (<c>HWND_MESSAGE</c>) mit <c>MOD_NOREPEAT</c>.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int HotkeyId = 0x4354;
    private static readonly nint HwndMessage = -3;

    private readonly ILogger<HotkeyService> _logger;
    private HwndSource? _source;
    private bool _registered;

    /// <summary>
    /// Erzeugt den Dienst; registriert wird erst mit <see cref="Register"/>.
    /// </summary>
    /// <param name="logger">Logger.</param>
    public HotkeyService(ILogger<HotkeyService> logger) => _logger = logger;

    /// <summary>Der Hotkey wurde gedrückt (UI-Thread).</summary>
    public event EventHandler? Pressed;

    /// <summary>Aktuell registrierter Hotkey.</summary>
    public Hotkey Current { get; private set; }

    /// <summary>
    /// Registriert den Hotkey neu; ein vorher registrierter wird freigegeben.
    /// </summary>
    /// <param name="text">Hotkey-Text aus der Konfiguration; leer = aus.</param>
    /// <returns><see langword="false"/>, wenn der Text ungültig ist oder die Kombination schon belegt ist.</returns>
    public bool Register(string? text)
    {
        Unregister();
        if (!HotkeyParser.TryParse(text, out var hotkey))
        {
            _logger.LogWarning("Hotkey „{Hotkey}“ ist ungültig", text);
            return false;
        }

        Current = hotkey;
        if (hotkey.IsEmpty)
        {
            _logger.LogInformation("Hotkey aus");
            return true;
        }

        _source ??= CreateSource();
        var modifiers = (uint)hotkey.Modifiers | NativeMethods.ModNoRepeat;
        if (NativeMethods.RegisterHotKey(_source.Handle, HotkeyId, modifiers, (uint)hotkey.VirtualKey) == 0)
        {
            _logger.LogWarning("Hotkey {Hotkey} konnte nicht registriert werden (Fehler {Error})", hotkey, Marshal.GetLastPInvokeError());
            return false;
        }

        _registered = true;
        _logger.LogInformation("Hotkey {Hotkey} registriert", hotkey);
        return true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Unregister();
        _source?.Dispose();
        _source = null;
    }

    private void Unregister()
    {
        if (_registered && _source is not null)
        {
            NativeMethods.UnregisterHotKey(_source.Handle, HotkeyId);
        }

        _registered = false;
    }

    private HwndSource CreateSource()
    {
        var source = new HwndSource(new HwndSourceParameters("CCTVTray.Hotkey") { ParentWindow = HwndMessage, WindowStyle = 0 });
        source.AddHook(WndProc);
        return source;
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == NativeMethods.WmHotkey && wParam == HotkeyId)
        {
            _logger.LogInformation("Hotkey {Hotkey} pressed", Current);
            handled = true;
            Pressed?.Invoke(this, EventArgs.Empty);
        }

        return 0;
    }
}
