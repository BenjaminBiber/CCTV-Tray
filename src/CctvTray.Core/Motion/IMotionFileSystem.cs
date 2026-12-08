namespace CctvTray.Core.Motion;

/// <summary>Kleine Dateisystem-Abstraktion für <see cref="MotionEventStore"/> und <see cref="MotionRetention"/>.</summary>
public interface IMotionFileSystem
{
    /// <summary>Gibt an, ob die Datei existiert.</summary>
    /// <param name="path">Absoluter Pfad.</param>
    /// <returns><c>true</c>, wenn vorhanden.</returns>
    bool FileExists(string path);

    /// <summary>Liest eine Textdatei (UTF-8).</summary>
    /// <param name="path">Absoluter Pfad.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Inhalt.</returns>
    Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken);

    /// <summary>Hängt Text an (UTF-8 ohne BOM) und legt fehlende Ordner an.</summary>
    /// <param name="path">Absoluter Pfad.</param>
    /// <param name="text">Anzuhängender Text.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Abschluss.</returns>
    Task AppendAllTextAsync(string path, string text, CancellationToken cancellationToken);

    /// <summary>Ersetzt eine Textdatei (UTF-8 ohne BOM) und legt fehlende Ordner an.</summary>
    /// <param name="path">Absoluter Pfad.</param>
    /// <param name="text">Neuer Inhalt.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Abschluss.</returns>
    Task WriteAllTextAsync(string path, string text, CancellationToken cancellationToken);

    /// <summary>Verschiebt eine Datei und überschreibt das Ziel.</summary>
    /// <param name="source">Quelle.</param>
    /// <param name="target">Ziel.</param>
    void Move(string source, string target);

    /// <summary>Löscht eine Datei; fehlt sie, passiert nichts. Ein danach leerer Ordner wird mit entfernt.</summary>
    /// <param name="path">Absoluter Pfad.</param>
    void Delete(string path);

    /// <summary>Größe einer Datei in Bytes; 0, wenn sie fehlt.</summary>
    /// <param name="path">Absoluter Pfad.</param>
    /// <returns>Größe.</returns>
    long GetFileSize(string path);
}
