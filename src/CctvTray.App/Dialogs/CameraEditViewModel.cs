using CommunityToolkit.Mvvm.ComponentModel;
using CctvTray.Core.Settings;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Daten des Dialogs „Kamera hinzufügen/bearbeiten“: Name, Stream-URL, Status der Live-Vorschau.
/// Gespeichert werden darf auch, wenn die Vorschau kein Signal hatte (FR-031).
/// </summary>
public sealed partial class CameraEditViewModel : ObservableObject
{
    private readonly Camera? _original;
    private readonly IReadOnlyList<Camera> _others;

    /// <summary>
    /// Erzeugt die Daten für eine neue oder eine bestehende Kamera.
    /// </summary>
    /// <param name="original">Bearbeitete Kamera; <c>null</c> für eine neue.</param>
    /// <param name="others">Die übrigen Kameras, gegen die die URL auf Doppelung geprüft wird.</param>
    public CameraEditViewModel(Camera? original, IReadOnlyList<Camera> others)
    {
        _original = original;
        _others = others;
        Name = original?.Name ?? "";
        StreamUrl = original?.StreamUrl ?? "";
    }

    /// <summary>Titel des Fensters.</summary>
    public string Title => _original is null ? "Kamera hinzufügen – CCTV Tray" : "Kamera bearbeiten – CCTV Tray";

    /// <summary>Anzeigename.</summary>
    [ObservableProperty]
    public partial string Name { get; set; }

    /// <summary>Stream-URL der HLS-Playlist.</summary>
    [ObservableProperty]
    public partial string StreamUrl { get; set; }

    /// <summary>Fehlermeldungen der letzten Prüfung.</summary>
    [ObservableProperty]
    public partial string Errors { get; set; } = "";

    /// <summary>Status der Vorschau für die Anzeige.</summary>
    [ObservableProperty]
    public partial string PreviewStatus { get; set; } = "Keine Vorschau";

    /// <summary>Ergebnis nach erfolgreichem Speichern.</summary>
    public Camera? Result { get; private set; }

    /// <summary>
    /// Übernimmt einen Kachelzustand der Vorschau (<c>tile.state</c>).
    /// </summary>
    /// <param name="state"><c>idle</c>, <c>connecting</c>, <c>live</c> oder <c>nosignal</c>.</param>
    /// <param name="reason">Grund bei <c>nosignal</c>.</param>
    public void SetPreviewState(string state, string? reason) => PreviewStatus = state switch
    {
        "connecting" => "Verbinde …",
        "live" => "Live",
        "nosignal" => reason is { Length: > 0 } ? $"Kein Signal ({reason}) – speichern ist trotzdem möglich" : "Kein Signal – speichern ist trotzdem möglich",
        _ => "Keine Vorschau",
    };

    /// <summary>
    /// Prüft die Eingaben und setzt <see cref="Result"/>.
    /// </summary>
    /// <returns><c>true</c>, wenn gespeichert werden darf.</returns>
    public bool TrySave()
    {
        var errors = CameraList.ValidateEntry(Name, StreamUrl, _others);
        if (errors.Count > 0)
        {
            Errors = string.Join(Environment.NewLine, errors);
            return false;
        }

        Errors = "";
        var name = Name.Trim();
        var url = StreamUrl.Trim();
        Result = _original is null
            ? new Camera { Id = Guid.NewGuid(), Name = name, StreamUrl = url }
            : _original with { Name = name, StreamUrl = url };
        return true;
    }
}
