namespace CctvTray.Core.Motion;

/// <summary>Treffer im Zonen-Editor: welche Zone und welcher Teil davon.</summary>
/// <param name="Index">Index der Zone in der Liste.</param>
/// <param name="Handle">Fläche oder Ziehgriff.</param>
public readonly record struct ZoneHit(int Index, ZoneHandle Handle);
