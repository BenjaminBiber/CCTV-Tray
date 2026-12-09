using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CctvTray.Core.Motion;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Daten der Vollbild-Ansicht (specs/003 FR-213): aktuelles Ereignis, Blättern in Reihenfolge und Filter der Liste
/// „Bewegungen“ (<see cref="EventNavigator"/>), Spur für den roten Rahmen, Löschen und Zielpfade beim Speichern.
/// </summary>
public sealed partial class MotionViewerViewModel : ObservableObject
{
    private readonly MotionEventsViewModel _list;

    /// <summary>Erzeugt das ViewModel.</summary>
    /// <param name="list">Liste „Bewegungen“ (Reihenfolge, Filter, Speicher).</param>
    /// <param name="start">Zuerst angezeigtes Ereignis.</param>
    public MotionViewerViewModel(MotionEventsViewModel list, MotionEvent start)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(start);
        _list = list;
        Current = start;
    }

    /// <summary>Rahmen an/aus; gilt für die ganze Sitzung der App (Standard an).</summary>
    public static bool ShowBoxSession { get; set; } = true;

    /// <summary>Angezeigtes Ereignis.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(ClipPath), nameof(ImagePath))]
    public partial MotionEvent Current { get; private set; }

    /// <summary>Spur des aktuellen Ereignisses; leer, wenn keine vorhanden oder lesbar ist.</summary>
    public IReadOnlyList<MotionTrackPoint> Track { get; private set; } = [];

    /// <summary>Kopfzeile im Bild: Kamera und Zeit.</summary>
    public string Title => $"{Current.CameraName.ToUpperInvariant()}  {MotionEventList.FormatTime(Current.StartUtc)}";

    /// <summary>Absoluter Pfad des Clips, falls die Datei existiert.</summary>
    public string? ClipPath => Existing(Current.ClipFile);

    /// <summary>Absoluter Pfad des Ereignisbilds, falls die Datei existiert.</summary>
    public string? ImagePath => Existing(Current.ImageFile) ?? Existing(Current.ThumbFile);

    /// <summary>Lädt die Spur des aktuellen Ereignisses.</summary>
    /// <returns>Abschluss.</returns>
    public async Task LoadTrackAsync()
    {
        Track = [];
        if (Existing(Current.TrackFile) is not { } path)
        {
            return;
        }

        try
        {
            var json = await File.ReadAllTextAsync(path).ConfigureAwait(true);
            Track = MotionTrack.Parse(json) ?? [];
        }
        catch (IOException)
        {
            Track = [];
        }
    }

    /// <summary>Wechselt zum nächsten (<paramref name="forward"/>) bzw. vorherigen Ereignis der Liste.</summary>
    /// <param name="forward"><c>true</c> = nächstes.</param>
    /// <returns><c>true</c>, wenn gewechselt wurde; an den Enden <c>false</c>.</returns>
    public bool Move(bool forward)
    {
        var events = _list.VisibleEvents;
        var target = forward ? EventNavigator.Next(events, Current.Id) : EventNavigator.Previous(events, Current.Id);
        if (target is null)
        {
            return false;
        }

        Current = target;
        _list.Select(target.Id);
        return true;
    }

    /// <summary>Löscht das aktuelle Ereignis samt Dateien und wechselt zum nächsten.</summary>
    /// <returns><c>true</c>, wenn ein weiteres Ereignis angezeigt wird; <c>false</c> = Ansicht schließen.</returns>
    public async Task<bool> DeleteCurrentAsync()
    {
        var next = EventNavigator.AfterDelete(_list.VisibleEvents, Current.Id);
        await _list.DeleteAsync(Current).ConfigureAwait(true);
        if (next is null)
        {
            return false;
        }

        Current = next;
        _list.Select(next.Id);
        return true;
    }

    /// <summary>Vorgeschlagener Dateiname beim Speichern (ohne Endung).</summary>
    public string SuggestedName => ExportNames.SuggestStem(Current.CameraName, Current.StartUtc.LocalDateTime);

    /// <summary>Kopiert Clip und Bild des aktuellen Ereignisses unter den gewählten Namensstamm.</summary>
    /// <param name="chosenPath">Im Dialog gewählter Pfad.</param>
    /// <returns>Abschluss.</returns>
    public async Task SaveAsync(string chosenPath)
    {
        var (video, image) = ExportNames.Targets(chosenPath);
        var clip = ClipPath;
        var picture = ImagePath;
        await Task.Run(() =>
        {
            if (clip is not null)
            {
                File.Copy(clip, video, overwrite: true);
            }

            if (picture is not null)
            {
                File.Copy(picture, image, overwrite: true);
            }
        }).ConfigureAwait(true);
    }

    private string? Existing(string? relative)
    {
        if (string.IsNullOrEmpty(relative))
        {
            return null;
        }

        var path = _list.GetFullPath(relative);
        return File.Exists(path) ? path : null;
    }
}
