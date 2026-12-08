using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CctvTray.App.Discovery;
using CctvTray.Core.Discovery;
using CctvTray.Core.Settings;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Daten des Dialogs „Von Webseite erkennen“ (US3 Szenarien 2–4, FR-032–FR-034): URL-Eingabe, Fortschritt mit
/// Abbrechen, Ergebnisliste mit Auswahl und editierbarem Namen, Meldung bei leerem Ergebnis und Übernahme
/// ohne Duplikate.
/// </summary>
public sealed partial class DiscoveryViewModel : ObservableObject
{
    /// <summary>Meldung, wenn nichts gefunden wurde.</summary>
    public const string NothingFoundMessage = "Keine Streams gefunden.";

    /// <summary>Hinweis, wenn nichts gefunden wurde.</summary>
    public const string NothingFoundHint =
        "Manche Seiten starten ihre Videos erst nach einem Cookie-Banner, einem Login oder einem Klick. "
        + "Die Erkennung klickt bewusst nichts an. Die Stream-Adresse (.m3u8) lässt sich manuell eintragen.";

    private readonly StreamDiscoveryService _discovery;
    private readonly IReadOnlyList<Camera> _existing;
    private Uri? _pageUri;

    /// <summary>
    /// Erzeugt die Daten.
    /// </summary>
    /// <param name="discovery">Erkennungsdienst.</param>
    /// <param name="existing">Kameras, die schon in der Liste stehen (Duplikatprüfung).</param>
    public DiscoveryViewModel(StreamDiscoveryService discovery, IReadOnlyList<Camera> existing)
    {
        _discovery = discovery;
        _existing = existing;
    }

    /// <summary>Übernahme bestätigt; <see cref="Accepted"/> enthält die neuen Kameras.</summary>
    public event EventHandler? Applied;

    /// <summary>Der Nutzer will die Kamera von Hand eintragen.</summary>
    public event EventHandler? ManualAddRequested;

    /// <summary>Eingegebene Adresse der Webseite.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    public partial string PageUrl { get; set; } = "";

    /// <summary>Die Erkennung läuft.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(ApplyCommand))]
    public partial bool IsRunning { get; set; }

    /// <summary>Gegenteil von <see cref="IsRunning"/>.</summary>
    public bool IsIdle => !IsRunning;

    /// <summary>Fortschrittstext.</summary>
    [ObservableProperty]
    public partial string Progress { get; set; } = "";

    /// <summary>Meldung nach dem Lauf (nichts gefunden, Fehler, abgebrochen).</summary>
    [ObservableProperty]
    public partial string Message { get; set; } = "";

    /// <summary>Hinweis unter der Meldung.</summary>
    [ObservableProperty]
    public partial string Hint { get; set; } = "";

    /// <summary>Ob „Manuell hinzufügen“ angeboten wird.</summary>
    [ObservableProperty]
    public partial bool OfferManualAdd { get; set; }

    /// <summary>Fehler bei der Übernahme.</summary>
    [ObservableProperty]
    public partial string Errors { get; set; } = "";

    /// <summary>Gefundene Streams.</summary>
    public ObservableCollection<DiscoveryRow> Results { get; } = [];

    /// <summary>Markierte Zeile für die Vorschau.</summary>
    [ObservableProperty]
    public partial DiscoveryRow? SelectedResult { get; set; }

    /// <summary>Zustand der Vorschau der markierten Zeile.</summary>
    [ObservableProperty]
    public partial string PreviewStatus { get; set; } = "";

    /// <summary>Übersetzt den Zustand der Vorschau-Kachel in den Text unter der Vorschau.</summary>
    /// <param name="state"><c>connecting</c>, <c>live</c> oder <c>nosignal</c>.</param>
    /// <param name="reason">Grund bei <c>nosignal</c>.</param>
    public void SetPreviewState(string state, string? reason) => PreviewStatus = state switch
    {
        "connecting" => "Verbinde …",
        "live" => "Live",
        "nosignal" => reason is { Length: > 0 } ? $"Kein Signal ({reason})" : "Kein Signal",
        _ => "Keine Vorschau",
    };

    /// <summary>Die nach <see cref="Applied"/> anzulegenden Kameras.</summary>
    public IReadOnlyList<Camera> Accepted { get; private set; } = [];

    /// <summary>Startet die Erkennung; <c>StartCancelCommand</c> bricht sie ab.</summary>
    /// <param name="cancellationToken">Abbruch über <c>StartCancelCommand</c>.</param>
    [RelayCommand(CanExecute = nameof(CanStart), IncludeCancelCommand = true)]
    private async Task StartAsync(CancellationToken cancellationToken)
    {
        Results.Clear();
        Message = "";
        Hint = "";
        Errors = "";
        OfferManualAdd = false;
        if (!TryParsePage(PageUrl, out var page))
        {
            Message = "Bitte eine Webseiten-Adresse mit http:// oder https:// eingeben.";
            return;
        }

        _pageUri = page;
        IsRunning = true;
        try
        {
            var progress = new Progress<string>(text => Progress = text);
            var outcome = await _discovery.DiscoverAsync(page, _existing, progress, cancellationToken);
            foreach (var result in outcome.Results)
            {
                Results.Add(new DiscoveryRow(result));
            }

            SelectedResult = Results.FirstOrDefault();
            if (outcome.Error is { } error)
            {
                Message = error;
                Hint = "Adresse prüfen oder die Stream-Adresse manuell eintragen.";
                OfferManualAdd = true;
            }
            else if (Results.Count == 0)
            {
                Message = NothingFoundMessage;
                Hint = NothingFoundHint;
                OfferManualAdd = true;
            }
            else
            {
                var configured = Results.Count(row => row.AlreadyConfigured);
                Message = configured > 0
                    ? $"{Results.Count} Stream(s) gefunden, davon {configured} bereits eingerichtet."
                    : $"{Results.Count} Stream(s) gefunden.";
            }
        }
        catch (OperationCanceledException)
        {
            Message = "Erkennung abgebrochen.";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Message = $"Die Erkennung ist fehlgeschlagen: {ex.Message}";
            OfferManualAdd = true;
        }
        finally
        {
            Progress = "";
            IsRunning = false;
        }
    }

    /// <summary>Übernimmt die ausgewählten Streams als neue Kameras.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Apply()
    {
        var picked = Results.Where(row => row.Selected && !row.AlreadyConfigured).ToList();
        if (picked.Count == 0 || _pageUri is null)
        {
            Errors = "Bitte mindestens einen neuen Stream auswählen.";
            return;
        }

        var invalid = picked.Where(row => row.Name.Trim().Length is < 1 or > CameraList.MaxNameLength).ToList();
        if (invalid.Count > 0)
        {
            Errors = $"Der Name muss 1–{CameraList.MaxNameLength} Zeichen lang sein ({string.Join(", ", invalid.Select(row => row.StreamUrl))}).";
            return;
        }

        Accepted = DiscoveryResults.ToCameras(picked.Select(row => new DiscoveryPick(row.StreamUrl, row.Name)), _pageUri, _existing);
        Errors = "";
        Applied?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Wechselt zur manuellen Eingabe.</summary>
    [RelayCommand]
    private void ManualAdd() => ManualAddRequested?.Invoke(this, EventArgs.Empty);

    private bool CanStart() => !IsRunning && !string.IsNullOrWhiteSpace(PageUrl);

    private static bool TryParsePage(string value, out Uri page)
    {
        var text = value.Trim();
        if (!text.Contains("://", StringComparison.Ordinal))
        {
            text = "https://" + text;
        }

        return CameraList.TryParseStreamUrl(text, out page);
    }
}
