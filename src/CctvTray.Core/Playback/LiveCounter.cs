namespace CctvTray.Core.Playback;

/// <summary>
/// Zählt aus <c>tile.state</c>-Meldungen die Kacheln im Zustand <c>live</c> und baut den Tray-Tooltip
/// <c>CCTV Tray – n Kameras (m live)</c> (contracts/ui-contract.md › Tray-Icon).
/// </summary>
public sealed class LiveCounter
{
    private readonly HashSet<Guid> _live = [];

    /// <summary>Anzahl Kameras im Zustand <c>live</c>.</summary>
    public int LiveCount => _live.Count;

    /// <summary>
    /// Übernimmt einen Kachelzustand.
    /// </summary>
    /// <param name="cameraId">ID der Kamera.</param>
    /// <param name="state">Neuer Zustand.</param>
    /// <returns><see langword="true"/>, wenn sich die Zahl geändert hat.</returns>
    public bool Update(Guid cameraId, string state) =>
        state == "live" ? _live.Add(cameraId) : _live.Remove(cameraId);

    /// <summary>
    /// Vergisst Kameras, die nicht mehr konfiguriert sind.
    /// </summary>
    /// <param name="cameraIds">Aktuell konfigurierte Kameras.</param>
    public void Retain(IEnumerable<Guid> cameraIds)
    {
        var keep = cameraIds.ToHashSet();
        _live.RemoveWhere(id => !keep.Contains(id));
    }

    /// <summary>Alle Kacheln gelten als nicht live (z. B. nach <c>streams.stop</c>).</summary>
    public void Clear() => _live.Clear();

    /// <summary>
    /// Baut den Tooltip-Text.
    /// </summary>
    /// <param name="cameraCount">Anzahl konfigurierter Kameras.</param>
    /// <returns>Text wie <c>CCTV Tray – 4 Kameras (2 live)</c>.</returns>
    public string ToolTip(int cameraCount) =>
        $"CCTV Tray – {cameraCount} Kameras ({LiveCount} live)";
}
