using CommunityToolkit.Mvvm.ComponentModel;
using CctvTray.Core.Discovery;

namespace CctvTray.App.Dialogs;

/// <summary>Zeile der Ergebnisliste im Erkennungsdialog: Auswahl und Name sind bearbeitbar.</summary>
public sealed partial class DiscoveryRow : ObservableObject
{
    /// <summary>
    /// Übernimmt ein Ergebnis der Erkennung.
    /// </summary>
    /// <param name="result">Das Ergebnis.</param>
    public DiscoveryRow(DiscoveryResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        StreamUrl = result.StreamUrl;
        IsMaster = result.IsMaster;
        AlreadyConfigured = result.AlreadyConfigured;
        Name = result.SuggestedName;
        Selected = result.Selected;
    }

    /// <summary>Adresse der Playlist.</summary>
    public string StreamUrl { get; }

    /// <summary>Ob die Playlist eine Master-Playlist ist.</summary>
    public bool IsMaster { get; }

    /// <summary>Ob der Stream schon als Kamera eingerichtet ist; dann ist er nicht auswählbar.</summary>
    public bool AlreadyConfigured { get; }

    /// <summary>Ob der Stream ausgewählt werden kann.</summary>
    public bool CanSelect => !AlreadyConfigured;

    /// <summary>Hinweis in der Liste.</summary>
    public string Status => AlreadyConfigured ? "bereits eingerichtet" : "neu";

    /// <summary>Zur Übernahme ausgewählt.</summary>
    [ObservableProperty]
    public partial bool Selected { get; set; }

    /// <summary>Name der neuen Kamera.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = "";
}
