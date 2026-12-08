namespace CctvTray.Core.Streaming;

/// <summary>Ein laufender Encoder-Prozess (in der App: ffmpeg in einem Job-Objekt).</summary>
public interface IStreamEncoder : IAsyncDisposable
{
    /// <summary>Endet mit dem Exit-Code, sobald der Prozess beendet ist.</summary>
    Task<int> Exited { get; }

    /// <summary>Letzte Fehlerzeilen des Prozesses (gekürzt) für Meldung und Log; <c>null</c>, wenn es keine gab.</summary>
    string? LastError { get; }

    /// <summary>Beendet den Prozess sauber und erzwingt das Ende nach einer Frist.</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Ein Task, der nach dem Prozessende endet.</returns>
    Task StopAsync(CancellationToken cancellationToken = default);
}
