using System.Globalization;

namespace CctvTray.Core.Motion;

/// <summary>
/// Logik des Fensters „Bewegungen…“ (specs/003 US4, FR-209) ohne UI: Sortierung (neueste zuerst),
/// Filter nach Kamera, Live-Aktualisierung einzelner Ereignisse und Texte für Zeit und Dauer.
/// </summary>
public static class MotionEventList
{
    /// <summary>Text der Dauer, solange die Bewegung läuft oder das Ende fehlt.</summary>
    public const string RunningText = "läuft";

    /// <summary>Sortiert neueste zuerst und filtert optional nach Kamera.</summary>
    /// <param name="events">Alle Ereignisse.</param>
    /// <param name="cameraId">Kamera oder <c>null</c> für alle.</param>
    /// <returns>Gefilterte, sortierte Liste.</returns>
    public static IReadOnlyList<MotionEvent> Apply(IEnumerable<MotionEvent> events, Guid? cameraId)
    {
        ArgumentNullException.ThrowIfNull(events);
        return [.. events
            .Where(e => cameraId is null || e.CameraId == cameraId)
            .OrderByDescending(e => e.StartUtc)];
    }

    /// <summary>Ersetzt ein Ereignis mit gleicher <c>id</c> oder fügt es hinzu (Beginn und Ende kommen getrennt).</summary>
    /// <param name="events">Bisherige Ereignisse.</param>
    /// <param name="motionEvent">Neues oder abgeschlossenes Ereignis.</param>
    /// <returns>Neue Liste, neueste zuerst.</returns>
    public static IReadOnlyList<MotionEvent> Upsert(IEnumerable<MotionEvent> events, MotionEvent motionEvent)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(motionEvent);
        return Apply(events.Where(e => e.Id != motionEvent.Id).Append(motionEvent), null);
    }

    /// <summary>Kameras für den Filter: je ID der Name des jüngsten Ereignisses, alphabetisch.</summary>
    /// <param name="events">Alle Ereignisse.</param>
    /// <returns>ID und Name.</returns>
    public static IReadOnlyList<KeyValuePair<Guid, string>> Cameras(IEnumerable<MotionEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        return [.. events
            .GroupBy(e => e.CameraId)
            .Select(g => new KeyValuePair<Guid, string>(g.Key, g.MaxBy(e => e.StartUtc)!.CameraName))
            .OrderBy(p => p.Value, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Datum und Uhrzeit in Ortszeit, z. B. <c>08.12.2026 13:04:05</c>.</summary>
    /// <param name="startUtc">Beginn.</param>
    /// <param name="timeZone">Zeitzone, Standard ist die lokale.</param>
    /// <returns>Text.</returns>
    public static string FormatTime(DateTimeOffset startUtc, TimeZoneInfo? timeZone = null) =>
        TimeZoneInfo.ConvertTime(startUtc, timeZone ?? TimeZoneInfo.Local)
            .ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>Länge des Clips als <c>m:ss</c>, z. B. <c>0:12</c>; leer ohne Clip.</summary>
    /// <param name="clipDurationMs">Länge in Millisekunden oder <c>null</c>.</param>
    /// <returns>Text.</returns>
    public static string FormatClipLength(long? clipDurationMs)
    {
        if (clipDurationMs is not { } ms || ms < 0)
        {
            return "";
        }

        var seconds = (long)Math.Round(ms / 1000.0);
        return string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
    }

    /// <summary>Dauer als Text: <c>12 s</c>, <c>3 min 05 s</c>, <c>1 h 02 min</c> oder <see cref="RunningText"/>.</summary>
    /// <param name="startUtc">Beginn.</param>
    /// <param name="endUtc">Ende oder <c>null</c>.</param>
    /// <returns>Text.</returns>
    public static string FormatDuration(DateTimeOffset startUtc, DateTimeOffset? endUtc)
    {
        if (endUtc is null)
        {
            return RunningText;
        }

        var duration = endUtc.Value - startUtc;
        if (duration < TimeSpan.Zero)
        {
            duration = TimeSpan.Zero;
        }

        var seconds = (long)Math.Round(duration.TotalSeconds);
        return seconds switch
        {
            < 60 => $"{seconds} s",
            < 3600 => string.Create(CultureInfo.InvariantCulture, $"{seconds / 60} min {seconds % 60:00} s"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600} h {seconds % 3600 / 60:00} min"),
        };
    }
}
