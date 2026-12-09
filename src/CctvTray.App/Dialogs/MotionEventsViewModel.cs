using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CctvTray.Core.Motion;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Daten des Fensters „Bewegungen…“ (specs/003 US4, FR-209): Ereignisse aus dem <see cref="MotionEventStore"/>,
/// neueste zuerst, Filter nach Kamera, Live-Aktualisierung über <see cref="OnEventStored"/> und „Alle löschen“.
/// Sortierung, Filter und Texte stecken in <see cref="MotionEventList"/>.
/// </summary>
public sealed partial class MotionEventsViewModel : ObservableObject
{
    private readonly MotionEventStore _store;
    private IReadOnlyList<MotionEvent> _all = [];

    /// <summary>Erzeugt das ViewModel; die Daten kommen mit <see cref="LoadAsync"/>.</summary>
    /// <param name="store">Ereignisspeicher.</param>
    public MotionEventsViewModel(MotionEventStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        Filters.Add(MotionCameraFilter.All);
        SelectedFilter = MotionCameraFilter.All;
    }

    /// <summary>Ereignisordner.</summary>
    public string Folder => _store.Folder;

    /// <summary>Angezeigte Ereignisse.</summary>
    public ObservableCollection<MotionEventRow> Rows { get; } = [];

    /// <summary>Kamerafilter, erster Eintrag „Alle Kameras“.</summary>
    public ObservableCollection<MotionCameraFilter> Filters { get; } = [];

    /// <summary>Gewählter Filter.</summary>
    [ObservableProperty]
    public partial MotionCameraFilter SelectedFilter { get; set; }

    /// <summary>Gewählte Zeile.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ShowCameraCommand))]
    public partial MotionEventRow? SelectedRow { get; set; }

    /// <summary>Statuszeile, z. B. „3 Ereignisse“.</summary>
    [ObservableProperty]
    public partial string Summary { get; set; } = "";

    /// <summary>„Kamera anzeigen“ angefordert; Argument ist die Kamera-ID.</summary>
    public event EventHandler<Guid>? ShowCameraRequested;

    /// <summary>Lädt alle Ereignisse aus dem Speicher.</summary>
    /// <returns>Abschluss.</returns>
    public async Task LoadAsync()
    {
        _all = await _store.LoadAsync().ConfigureAwait(true);
        Refresh();
    }

    /// <summary>Übernimmt ein neues oder abgeschlossenes Ereignis (auf dem UI-Thread aufrufen).</summary>
    /// <param name="motionEvent">Ereignis.</param>
    public void OnEventStored(MotionEvent motionEvent)
    {
        _all = MotionEventList.Upsert(_all, motionEvent);
        Refresh();
    }

    /// <summary>Löscht alle Ereignisse samt Bildern und leert die Liste.</summary>
    /// <returns>Abschluss.</returns>
    public async Task DeleteAllAsync()
    {
        await _store.DeleteAllAsync().ConfigureAwait(true);
        _all = [];
        Refresh();
    }

    /// <summary>Angezeigte Ereignisse in Reihenfolge und Filter der Liste.</summary>
    public IReadOnlyList<MotionEvent> VisibleEvents => [.. Rows.Select(r => r.Event)];

    /// <summary>Absoluter Pfad zu einem Pfad relativ zum Ereignisordner.</summary>
    /// <param name="relative">Relativer Pfad.</param>
    /// <returns>Absoluter Pfad.</returns>
    public string GetFullPath(string relative) => _store.GetFullPath(relative);

    /// <summary>Wählt die Zeile eines Ereignisses aus, falls sichtbar.</summary>
    /// <param name="id">Ereignis.</param>
    public void Select(Guid id) => SelectedRow = Rows.FirstOrDefault(r => r.Event.Id == id) ?? SelectedRow;

    /// <summary>Löscht ein Ereignis samt Bildern, Clip und Spur und nimmt es aus der Liste.</summary>
    /// <param name="motionEvent">Ereignis.</param>
    /// <returns>Abschluss.</returns>
    public async Task DeleteAsync(MotionEvent motionEvent)
    {
        ArgumentNullException.ThrowIfNull(motionEvent);
        await _store.DeleteAsync(motionEvent).ConfigureAwait(true);
        _all = [.. _all.Where(e => e.Id != motionEvent.Id)];
        Refresh();
    }

    partial void OnSelectedFilterChanged(MotionCameraFilter value) => RefreshRows();

    [RelayCommand(CanExecute = nameof(CanShowCamera))]
    private void ShowCamera()
    {
        if (SelectedRow is { } row)
        {
            ShowCameraRequested?.Invoke(this, row.Event.CameraId);
        }
    }

    private bool CanShowCamera() => SelectedRow is not null;

    private void Refresh()
    {
        var selected = SelectedFilter;
        var cameras = MotionEventList.Cameras(_all).Select(c => new MotionCameraFilter(c.Key, c.Value)).ToList();
        if (!Filters.Skip(1).SequenceEqual(cameras))
        {
            while (Filters.Count > 1)
            {
                Filters.RemoveAt(1);
            }

            foreach (var camera in cameras)
            {
                Filters.Add(camera);
            }
        }

        // Verschwundene Kamera (z. B. nach „Alle löschen“) fällt auf „Alle Kameras“ zurück.
        SelectedFilter = Filters.FirstOrDefault(f => f.CameraId == selected?.CameraId) ?? MotionCameraFilter.All;
        RefreshRows();
    }

    private void RefreshRows()
    {
        var selectedId = SelectedRow?.Event.Id;
        var known = Rows.ToDictionary(r => r.Event.Id);
        var events = MotionEventList.Apply(_all, SelectedFilter?.CameraId);
        Rows.Clear();
        foreach (var motionEvent in events)
        {
            // Unveränderte Zeilen behalten ihr geladenes Vorschaubild.
            Rows.Add(known.TryGetValue(motionEvent.Id, out var row) && row.Event == motionEvent
                ? row
                : new MotionEventRow(motionEvent, _store));
        }

        SelectedRow = Rows.FirstOrDefault(r => r.Event.Id == selectedId);
        Summary = events.Count == 1 ? "1 Ereignis" : $"{events.Count} Ereignisse";
    }
}
