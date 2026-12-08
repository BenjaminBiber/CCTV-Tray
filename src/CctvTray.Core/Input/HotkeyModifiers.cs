namespace CctvTray.Core.Input;

/// <summary>Modifier eines globalen Hotkeys; die Werte entsprechen <c>MOD_*</c> von <c>RegisterHotKey</c>.</summary>
[Flags]
public enum HotkeyModifiers
{
    /// <summary>Kein Modifier.</summary>
    None = 0,

    /// <summary>Alt.</summary>
    Alt = 0x1,

    /// <summary>Strg.</summary>
    Control = 0x2,

    /// <summary>Umschalt.</summary>
    Shift = 0x4,

    /// <summary>Windows-Taste.</summary>
    Win = 0x8,
}
