namespace CctvTray.Core.Input;

/// <summary>
/// Wandelt Hotkey-Texte wie <c>Ctrl+Alt+K</c> in Modifier-Flags und Virtual-Key um, ohne Windows-Abhängigkeit
/// (data-model.md › AppSettings.hotkey). Erlaubt sind 1–4 verschiedene Modifier und eine Taste A–Z, 0–9 oder F1–F12.
/// </summary>
public static class HotkeyParser
{
    private const int VkF1 = 0x70;

    /// <summary>Parst einen Hotkey-Text; der leere String ergibt <see cref="Hotkey.None"/>.</summary>
    /// <param name="text">Text aus der Konfiguration.</param>
    /// <param name="hotkey">Ergebnis.</param>
    /// <returns><see langword="true"/>, wenn der Text gültig ist.</returns>
    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = Hotkey.None;
        if (text is null)
        {
            return false;
        }

        if (text.Length == 0)
        {
            return true;
        }

        var parts = text.Split('+');
        var modifiers = HotkeyModifiers.None;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var flag = parts[i] switch
            {
                "Ctrl" => HotkeyModifiers.Control,
                "Alt" => HotkeyModifiers.Alt,
                "Shift" => HotkeyModifiers.Shift,
                "Win" => HotkeyModifiers.Win,
                _ => HotkeyModifiers.None,
            };
            if (flag == HotkeyModifiers.None || modifiers.HasFlag(flag))
            {
                return false;
            }

            modifiers |= flag;
        }

        var key = ParseKey(parts[^1]);
        return key != 0 && TryCreate(modifiers, key, out hotkey);
    }

    /// <summary>Baut einen Hotkey aus einer gedrückten Kombination.</summary>
    /// <param name="modifiers">Gedrückte Modifier (mindestens einer).</param>
    /// <param name="virtualKey">Virtual-Key der Taste (A–Z, 0–9, F1–F12).</param>
    /// <param name="hotkey">Ergebnis.</param>
    /// <returns><see langword="true"/>, wenn die Kombination erlaubt ist.</returns>
    public static bool TryCreate(HotkeyModifiers modifiers, int virtualKey, out Hotkey hotkey)
    {
        hotkey = Hotkey.None;
        if (modifiers == HotkeyModifiers.None || KeyName(virtualKey) is null)
        {
            return false;
        }

        hotkey = new Hotkey(modifiers, virtualKey);
        return true;
    }

    /// <summary>Name einer erlaubten Taste.</summary>
    /// <param name="virtualKey">Virtual-Key.</param>
    /// <returns>Name wie <c>K</c>, <c>5</c> oder <c>F12</c>; <c>null</c>, wenn nicht erlaubt.</returns>
    public static string? KeyName(int virtualKey) => virtualKey switch
    {
        >= 'A' and <= 'Z' or >= '0' and <= '9' => ((char)virtualKey).ToString(),
        >= VkF1 and < VkF1 + 12 => $"F{virtualKey - VkF1 + 1}",
        _ => null,
    };

    private static int ParseKey(string name)
    {
        if (name.Length == 1 && name[0] is >= 'A' and <= 'Z' or >= '0' and <= '9')
        {
            return name[0];
        }

        if (name.Length is 2 or 3 && name[0] == 'F' && int.TryParse(name.AsSpan(1), out var n) && n is >= 1 and <= 12
            && name[1] != '0')
        {
            return VkF1 + n - 1;
        }

        return 0;
    }
}
