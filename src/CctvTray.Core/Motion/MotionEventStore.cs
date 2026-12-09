using System.Globalization;
using System.Text;
using System.Text.Json;
using CctvTray.Core.Snapshots;

namespace CctvTray.Core.Motion;

/// <summary>
/// Ereignisspeicher der Bewegungserkennung (specs/003 plan.md › MotionEventStore): Index <c>events.jsonl</c> mit einer
/// Zeile beim Beginn und einer zweiten mit gleicher <c>id</c> beim Ende; beim Laden gewinnt die letzte Zeile je <c>id</c>.
/// Bilder liegen unter <c>yyyy-MM-dd\&lt;Kamera&gt;_&lt;HHmmss&gt;.jpg</c> bzw. <c>_thumb.jpg</c>, Clip und Spur daneben als
/// <c>.mp4</c> bzw. <c>.track.json</c>; eine weitere Zeile trägt sie nach, wenn der Clip erst nach dem Ende fertig ist. Threadsicher.
/// </summary>
public sealed class MotionEventStore
{
    /// <summary>Dateiname des Index.</summary>
    public const string IndexFileName = "events.jsonl";

    /// <summary>Name des Ereignisordners.</summary>
    public const string FolderName = "Bewegung";

    private readonly IMotionFileSystem _fileSystem;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Erzeugt den Speicher.</summary>
    /// <param name="folder">Absoluter Ereignisordner, siehe <see cref="ResolveFolder"/>.</param>
    /// <param name="fileSystem">Dateizugriff.</param>
    public MotionEventStore(string folder, IMotionFileSystem fileSystem)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentNullException.ThrowIfNull(fileSystem);
        Folder = folder;
        _fileSystem = fileSystem;
    }

    /// <summary>Absoluter Ereignisordner.</summary>
    public string Folder { get; }

    /// <summary>Pfad des Index.</summary>
    public string IndexPath => Path.Combine(Folder, IndexFileName);

    /// <summary>Pfad, unter dem ein kaputter Index beiseitegelegt wird.</summary>
    public string BackupPath => IndexPath + ".bak";

    /// <summary>
    /// Ereignisordner: <c>&lt;CCTVTRAY_HOME&gt;\Bewegung</c>, falls gesetzt, sonst <c>Bilder\CCTV Tray\Bewegung</c>.
    /// </summary>
    /// <param name="home">Wert von <c>CCTVTRAY_HOME</c> oder <c>null</c>.</param>
    /// <param name="picturesFolder">Bilder-Ordner des Benutzers.</param>
    /// <returns>Absoluter Ordner.</returns>
    public static string ResolveFolder(string? home, string picturesFolder) =>
        string.IsNullOrWhiteSpace(home)
            ? Path.Combine(picturesFolder, "CCTV Tray", FolderName)
            : Path.Combine(home, FolderName);

    /// <summary>Relativer Pfad des Ereignisbilds.</summary>
    /// <param name="cameraName">Name der Kamera.</param>
    /// <param name="startLocal">Beginn in Ortszeit.</param>
    /// <param name="thumbnail"><c>true</c> für das Vorschaubild.</param>
    /// <returns>Pfad relativ zu <see cref="Folder"/>.</returns>
    public static string ImageFileName(string cameraName, DateTime startLocal, bool thumbnail) =>
        BaseName(cameraName, startLocal) + (thumbnail ? "_thumb.jpg" : ".jpg");

    /// <summary>Relativer Pfad des Videoclips (<c>yyyy-MM-dd\&lt;Kamera&gt;_&lt;HHmmss&gt;.mp4</c>).</summary>
    /// <param name="cameraName">Name der Kamera.</param>
    /// <param name="startLocal">Beginn in Ortszeit.</param>
    /// <returns>Pfad relativ zu <see cref="Folder"/>.</returns>
    public static string ClipFileName(string cameraName, DateTime startLocal) => BaseName(cameraName, startLocal) + ".mp4";

    /// <summary>Relativer Pfad der Spur zum Clip (<c>yyyy-MM-dd\&lt;Kamera&gt;_&lt;HHmmss&gt;.track.json</c>).</summary>
    /// <param name="cameraName">Name der Kamera.</param>
    /// <param name="startLocal">Beginn in Ortszeit.</param>
    /// <returns>Pfad relativ zu <see cref="Folder"/>.</returns>
    public static string TrackFileName(string cameraName, DateTime startLocal) => BaseName(cameraName, startLocal) + ".track.json";

    private static string BaseName(string cameraName, DateTime startLocal) =>
        Path.Combine(
            startLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            $"{SnapshotFileName.Sanitize(cameraName)}_{startLocal.ToString("HHmmss", CultureInfo.InvariantCulture)}");

    /// <summary>Absoluter Pfad zu einem relativen Bildpfad.</summary>
    /// <param name="relative">Pfad relativ zu <see cref="Folder"/>.</param>
    /// <returns>Absoluter Pfad.</returns>
    public string GetFullPath(string relative) => Path.Combine(Folder, relative);

    /// <summary>Trägt den Beginn eines Ereignisses ein.</summary>
    /// <param name="motionEvent">Ereignis ohne Ende.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Abschluss.</returns>
    public Task AppendStartAsync(MotionEvent motionEvent, CancellationToken cancellationToken = default) =>
        AppendAsync(motionEvent, cancellationToken);

    /// <summary>Trägt das Ende eines Ereignisses als zweite Zeile mit gleicher <c>id</c> ein.</summary>
    /// <param name="motionEvent">Vollständiges Ereignis mit <see cref="MotionEvent.EndUtc"/>.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Abschluss.</returns>
    public Task AppendEndAsync(MotionEvent motionEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(motionEvent);
        if (motionEvent.EndUtc is null)
        {
            throw new ArgumentException("Das Ende fehlt.", nameof(motionEvent));
        }

        return AppendAsync(motionEvent, cancellationToken);
    }

    /// <summary>Trägt einen nachträglich fertigen Clip als weitere Zeile mit gleicher <c>id</c> ein.</summary>
    /// <param name="motionEvent">Ereignis mit <see cref="MotionEvent.ClipFile"/>.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Abschluss.</returns>
    public Task AppendUpdateAsync(MotionEvent motionEvent, CancellationToken cancellationToken = default) =>
        AppendAsync(motionEvent, cancellationToken);

    /// <summary>
    /// Lädt alle Ereignisse, neueste zuerst. Ist der Index nicht lesbar, wird er als <c>.bak</c> beiseitegelegt
    /// und die Liste ist leer.
    /// </summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Ereignisse.</returns>
    public async Task<IReadOnlyList<MotionEvent>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Schreibt den Index neu, z. B. nach dem Aufräumen. Bilder bleiben unberührt.</summary>
    /// <param name="events">Verbleibende Ereignisse.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Abschluss.</returns>
    public async Task RewriteAsync(IEnumerable<MotionEvent> events, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);
        var builder = new StringBuilder();
        foreach (var motionEvent in events.OrderBy(e => e.StartUtc))
        {
            builder.Append(Serialize(motionEvent));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _fileSystem.WriteAllTextAsync(IndexPath, builder.ToString(), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Löscht alle Ereignisse samt Bildern, Clips und Spuren („Alle löschen“).</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Abschluss.</returns>
    public async Task DeleteAllAsync(CancellationToken cancellationToken = default)
    {
        var events = await LoadAsync(cancellationToken).ConfigureAwait(false);
        foreach (var motionEvent in events)
        {
            DeleteFiles(motionEvent);
        }

        await RewriteAsync([], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Löscht ein einzelnes Ereignis samt Bildern, Clip und Spur und entfernt es aus dem Index.</summary>
    /// <param name="motionEvent">Ereignis.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Abschluss.</returns>
    public async Task DeleteAsync(MotionEvent motionEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(motionEvent);
        DeleteFiles(motionEvent);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Unter derselben Sperre laden und schreiben, damit keine gleichzeitig angehängte Zeile verloren geht.
            var remaining = (await LoadCoreAsync(cancellationToken).ConfigureAwait(false)).Where(e => e.Id != motionEvent.Id);
            var builder = new StringBuilder();
            foreach (var other in remaining.OrderBy(e => e.StartUtc))
            {
                builder.Append(Serialize(other));
            }

            await _fileSystem.WriteAllTextAsync(IndexPath, builder.ToString(), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Löscht Bild, Vorschaubild, Clip und Spur eines Ereignisses (fehlende Dateien werden übergangen).</summary>
    /// <param name="motionEvent">Ereignis.</param>
    public void DeleteFiles(MotionEvent motionEvent)
    {
        ArgumentNullException.ThrowIfNull(motionEvent);
        foreach (var file in FilesOf(motionEvent))
        {
            _fileSystem.Delete(GetFullPath(file));
        }
    }

    /// <summary>Summe der Dateigrößen eines Ereignisses (Bilder, Clip, Spur) in Bytes.</summary>
    /// <param name="motionEvent">Ereignis.</param>
    /// <returns>Größe.</returns>
    public long GetFilesSize(MotionEvent motionEvent)
    {
        ArgumentNullException.ThrowIfNull(motionEvent);
        return FilesOf(motionEvent).Sum(file => _fileSystem.GetFileSize(GetFullPath(file)));
    }

    private static IEnumerable<string> FilesOf(MotionEvent motionEvent) =>
        new[] { motionEvent.ImageFile, motionEvent.ThumbFile, motionEvent.ClipFile, motionEvent.TrackFile }
            .Where(file => !string.IsNullOrEmpty(file))
            .Select(file => file!);

    private async Task<IReadOnlyList<MotionEvent>> LoadCoreAsync(CancellationToken cancellationToken)
    {
        if (!_fileSystem.FileExists(IndexPath))
        {
            return [];
        }

        var text = await _fileSystem.ReadAllTextAsync(IndexPath, cancellationToken).ConfigureAwait(false);
        var byId = new Dictionary<Guid, MotionEvent>();
        try
        {
            foreach (var line in text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                var motionEvent = JsonSerializer.Deserialize(line, MotionJsonContext.Default.MotionEvent);
                if (motionEvent is null || motionEvent.Id == Guid.Empty)
                {
                    throw new JsonException("Zeile ohne id.");
                }

                byId[motionEvent.Id] = motionEvent;
            }
        }
        catch (JsonException)
        {
            _fileSystem.Move(IndexPath, BackupPath);
            return [];
        }

        return [.. byId.Values.OrderByDescending(e => e.StartUtc)];
    }

    private async Task AppendAsync(MotionEvent motionEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(motionEvent);
        if (motionEvent.Id == Guid.Empty)
        {
            throw new ArgumentException("Die id fehlt.", nameof(motionEvent));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _fileSystem.AppendAllTextAsync(IndexPath, Serialize(motionEvent), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static string Serialize(MotionEvent motionEvent) =>
        JsonSerializer.Serialize(motionEvent, MotionJsonContext.Default.MotionEvent) + "\n";
}
