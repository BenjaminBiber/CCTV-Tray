using System.Text;

namespace CctvTray.Core.Input;

/// <summary>Geparster globaler Hotkey (data-model.md › AppSettings.hotkey).</summary>
/// <param name="Modifiers">Modifier-Flags.</param>
/// <param name="VirtualKey">Windows-Virtual-Key-Code der Taste; 0 = aus.</param>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, int VirtualKey)
{
    /// <summary>Kein Hotkey (leerer String in der Konfiguration).</summary>
    public static Hotkey None => default;

    /// <summary>Ob der Hotkey ausgeschaltet ist.</summary>
    public bool IsEmpty => VirtualKey == 0;

    /// <summary>Kanonische Schreibweise, z. B. <c>Ctrl+Alt+K</c>; leer, wenn aus.</summary>
    /// <returns>Text für die Konfiguration.</returns>
    public override string ToString()
    {
        if (IsEmpty)
        {
            return "";
        }

        var text = new StringBuilder();
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) text.Append("Ctrl+");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) text.Append("Alt+");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) text.Append("Shift+");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) text.Append("Win+");
        text.Append(HotkeyParser.KeyName(VirtualKey));
        return text.ToString();
    }
}
