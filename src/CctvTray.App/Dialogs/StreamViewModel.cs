using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CctvTray.App.Streaming;
using CctvTray.Core.Settings;
using CctvTray.Core.Streaming;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Daten des Dialogs „Meine Kamera streamen…“ (spec 002 US1, US3): Geräte-, Qualitäts- und Adressauswahl,
/// Senden starten/stoppen, Link und Hinweise. Die Auswahl wird im Abschnitt <c>stream</c> gespeichert.
/// </summary>
public sealed partial class StreamViewModel : ObservableObject, IDisposable
{
    private readonly SettingsStore _store;
    private readonly StreamSessionService _stream;
    private readonly DeviceCatalog _devices;
    private readonly Action<Action> _dispatch;
    private bool _loading;

    /// <summary>Übernimmt die gespeicherte Auswahl und meldet sich beim Sendedienst an.</summary>
    /// <param name="store">Settings mit Abschnitt <c>stream</c>.</param>
    /// <param name="stream">Sendedienst.</param>
    /// <param name="devices">Gerätekatalog.</param>
    /// <param name="dispatch">Führt eine Aktion auf dem UI-Thread aus.</param>
    public StreamViewModel(SettingsStore store, StreamSessionService stream, DeviceCatalog devices, Action<Action> dispatch)
    {
        _store = store;
        _stream = stream;
        _devices = devices;
        _dispatch = dispatch;
        var settings = store.Current.Stream;
        SelectedQuality = settings.Quality;
        Microphones.Add(StreamDialogText.NoAudio);
        SelectedMicrophone = StreamDialogText.NoAudio;
        _stream.StateChanged += OnStateChanged;
        UpdateState();
        UpdateLink();
    }

    /// <summary>Webcams laut DirectShow.</summary>
    public ObservableCollection<string> Cameras { get; } = [];

    /// <summary>Mikrofone, erster Eintrag „Kein Ton“.</summary>
    public ObservableCollection<string> Microphones { get; } = [];

    /// <summary>Wählbare Qualitätsstufen.</summary>
    public IReadOnlyList<KeyValuePair<StreamQuality, string>> Qualities { get; } =
    [
        new(StreamQuality.P480, "480p"),
        new(StreamQuality.P720, "720p (Standard)"),
        new(StreamQuality.P1080, "1080p"),
    ];

    /// <summary>LAN-Adressen; die Auswahl erscheint nur bei mehr als einer.</summary>
    public ObservableCollection<string> Addresses { get; } = [];

    /// <summary>Gewählte Webcam.</summary>
    [ObservableProperty]
    public partial string? SelectedCamera { get; set; }

    /// <summary>Gewähltes Mikrofon bzw. „Kein Ton“.</summary>
    [ObservableProperty]
    public partial string? SelectedMicrophone { get; set; }

    /// <summary>Gewählte Qualität.</summary>
    [ObservableProperty]
    public partial StreamQuality SelectedQuality { get; set; }

    /// <summary>Gewählte LAN-Adresse.</summary>
    [ObservableProperty]
    public partial string? SelectedAddress { get; set; }

    /// <summary>Mehr als eine LAN-Adresse vorhanden.</summary>
    [ObservableProperty]
    public partial bool HasMultipleAddresses { get; set; }

    /// <summary>Geräteliste wird geladen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditSelection))]
    public partial bool IsLoading { get; set; } = true;

    /// <summary>Text des Start-/Stopp-Knopfs.</summary>
    [ObservableProperty]
    public partial string ToggleText { get; set; } = "";

    /// <summary>Start-/Stopp-Knopf bedienbar.</summary>
    [ObservableProperty]
    public partial bool CanToggle { get; set; }

    /// <summary>Sendung läuft (Vorschau sichtbar).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditSelection))]
    public partial bool IsLive { get; set; }

    /// <summary>Auswahl änderbar (nur bei gestoppter Sendung nach dem Laden).</summary>
    public bool CanEditSelection => !IsLoading && _stream.State is StreamSessionState.Stopped or StreamSessionState.Failed;

    /// <summary>Link für Zuschauer.</summary>
    [ObservableProperty]
    public partial string Link { get; set; } = "";

    /// <summary>Status- oder Fehlerzeile.</summary>
    [ObservableProperty]
    public partial string Message { get; set; } = "";

    /// <summary>Vorgeschlagener freier Port nach „Port n ist belegt“.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPortSuggestion))]
    public partial int? SuggestedPort { get; set; }

    /// <summary>Ein Port-Vorschlag liegt vor.</summary>
    public bool HasPortSuggestion => SuggestedPort is not null;

    /// <summary>Firewall-Hinweis vor dem ersten Senden.</summary>
    public string FirewallHint => StreamDialogText.FirewallHint;

    /// <summary>Firewall-Hinweis zeigen (noch nie gesendet, d. h. noch kein Token).</summary>
    [ObservableProperty]
    public partial bool ShowFirewallHint { get; set; }

    /// <summary>Lokale Adresse der laufenden Sendung für die Vorschau.</summary>
    public Uri? PreviewUrl => _stream.LocalUrl;

    /// <summary>Lädt Geräte und Adressen (asynchron, mit Ladehinweis).</summary>
    /// <param name="cancellationToken">Abbruch beim Schließen.</param>
    /// <returns>Ein Task, der nach dem Laden endet.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        IsLoading = true;
        Message = "Suche Kameras und Mikrofone…";
        var settings = _store.Current.Stream;
        var devices = await _devices.ListAsync(cancellationToken);
        var addresses = await Task.Run(() => LanAddressSelector.Select(LanAddressSelector.ReadSystemAdapters()), cancellationToken);

        _loading = true;
        Cameras.Clear();
        foreach (var camera in devices.Where(d => d.Kind == CaptureDeviceKind.Video))
        {
            Cameras.Add(camera.Name);
        }

        foreach (var mic in devices.Where(d => d.Kind == CaptureDeviceKind.Audio))
        {
            Microphones.Add(mic.Name);
        }

        Addresses.Clear();
        foreach (var address in addresses)
        {
            Addresses.Add(address.Address.ToString());
        }

        SelectedCamera = Cameras.Contains(settings.VideoDevice ?? "") ? settings.VideoDevice : Cameras.FirstOrDefault();
        SelectedMicrophone = settings.AudioDevice is { } audio && Microphones.Contains(audio) ? audio : StreamDialogText.NoAudio;
        SelectedAddress = Addresses.Contains(settings.BindAddress ?? "") ? settings.BindAddress : Addresses.FirstOrDefault();
        HasMultipleAddresses = Addresses.Count > 1;
        _loading = false;

        IsLoading = false;
        Message = Cameras.Count == 0 && !_stream.UseTestSource ? StreamDialogText.NoCamera : "";
        if (FfmpegLocator.TryFind() is null)
        {
            Message = $"ffmpeg fehlt unter {FfmpegLocator.ExpectedPath} – Senden ist nicht möglich.";
        }
        else if (_stream.LastError is { } error && _stream.State == StreamSessionState.Stopped)
        {
            Message = error;
        }

        SaveSelection();
        UpdateState();
        UpdateLink();
    }

    /// <summary>Startet oder stoppt die Sendung.</summary>
    /// <returns>Ein Task, der nach dem Wechsel endet.</returns>
    [RelayCommand]
    public async Task ToggleAsync()
    {
        if (_stream.State == StreamSessionState.Live)
        {
            await _stream.StopStreamingAsync();
            return;
        }

        SaveSelection();
        Message = "";
        SuggestedPort = null;
        var live = await _stream.StartStreamingAsync();
        if (!live)
        {
            Message = _stream.LastError ?? "Senden fehlgeschlagen.";
            SuggestedPort = _stream.SuggestedPort;
        }

        UpdateState();
        UpdateLink();
    }

    /// <summary>Übernimmt den vorgeschlagenen Port und startet erneut.</summary>
    /// <returns>Ein Task, der nach dem Startversuch endet.</returns>
    [RelayCommand]
    public async Task UseSuggestedPortAsync()
    {
        if (SuggestedPort is not { } port)
        {
            return;
        }

        _store.Save(_store.Current with { Stream = _store.Current.Stream with { Port = port } });
        SuggestedPort = null;
        await ToggleAsync();
    }

    /// <summary>Erzeugt einen neuen Link; der alte liefert danach 404.</summary>
    public void RenewLink()
    {
        _stream.RenewToken();
        UpdateLink();
        Message = "Neuer Link erzeugt – der alte Link ist ungültig.";
    }

    /// <inheritdoc />
    public void Dispose() => _stream.StateChanged -= OnStateChanged;

    partial void OnSelectedCameraChanged(string? value)
    {
        SaveSelection();
        UpdateState();
    }

    partial void OnSelectedMicrophoneChanged(string? value) => SaveSelection();

    partial void OnSelectedQualityChanged(StreamQuality value) => SaveSelection();

    partial void OnSelectedAddressChanged(string? value)
    {
        SaveSelection();
        UpdateLink();
    }

    private void SaveSelection()
    {
        if (_loading || IsLoading)
        {
            return;
        }

        var current = _store.Current.Stream;
        var updated = current with
        {
            VideoDevice = SelectedCamera ?? current.VideoDevice,
            AudioDevice = SelectedMicrophone is null or StreamDialogText.NoAudio ? null : SelectedMicrophone,
            Quality = SelectedQuality,
            BindAddress = SelectedAddress,
        };
        if (updated != current)
        {
            _store.Save(_store.Current with { Stream = updated });
        }
    }

    private void OnStateChanged(object? sender, StreamStateChangedEventArgs e) => _dispatch(() =>
    {
        UpdateState();
        UpdateLink();
        if (e.Current == StreamSessionState.Failed && e.Reason is { } reason)
        {
            Message = reason;
        }
    });

    private void UpdateState()
    {
        var state = _stream.State;
        ToggleText = StreamDialogText.ToggleText(state);
        CanToggle = !IsLoading && StreamDialogText.CanToggle(state, _stream.UseTestSource || SelectedCamera is not null);
        IsLive = state == StreamSessionState.Live;
        ShowFirewallHint = _store.Current.Stream.Token is null;
        OnPropertyChanged(nameof(CanEditSelection));
        OnPropertyChanged(nameof(PreviewUrl));
    }

    private void UpdateLink() => Link = _stream.ShareUrl()?.AbsoluteUri ?? "";
}
