namespace CctvTray.Core.Motion;

/// <summary>Teil einer Zone, den der Zonen-Editor unter dem Mauszeiger findet.</summary>
public enum ZoneHandle
{
    /// <summary>Fläche der Zone: verschieben.</summary>
    Move,

    /// <summary>Ecke oben links: Größe ändern.</summary>
    TopLeft,

    /// <summary>Ecke oben rechts: Größe ändern.</summary>
    TopRight,

    /// <summary>Ecke unten links: Größe ändern.</summary>
    BottomLeft,

    /// <summary>Ecke unten rechts: Größe ändern.</summary>
    BottomRight,
}
