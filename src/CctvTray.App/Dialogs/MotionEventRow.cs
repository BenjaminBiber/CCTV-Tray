using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CctvTray.Core.Motion;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Zeile im Fenster „Bewegungen…“. Das Vorschaubild wird erst geladen, wenn die (virtualisierte) Liste die Zeile
/// anzeigt, im Hintergrund und mit <see cref="BitmapCacheOption.OnLoad"/>, damit die Datei nicht gesperrt bleibt.
/// </summary>
public sealed partial class MotionEventRow : ObservableObject
{
    private bool _thumbnailRequested;

    /// <summary>Erzeugt die Zeile.</summary>
    /// <param name="motionEvent">Ereignis.</param>
    /// <param name="store">Speicher für die absoluten Bildpfade.</param>
    public MotionEventRow(MotionEvent motionEvent, MotionEventStore store)
    {
        ArgumentNullException.ThrowIfNull(motionEvent);
        ArgumentNullException.ThrowIfNull(store);
        Event = motionEvent;
        ImagePath = string.IsNullOrEmpty(motionEvent.ImageFile) ? null : store.GetFullPath(motionEvent.ImageFile);
        ThumbPath = string.IsNullOrEmpty(motionEvent.ThumbFile) ? ImagePath : store.GetFullPath(motionEvent.ThumbFile);
    }

    /// <summary>Das Ereignis.</summary>
    public MotionEvent Event { get; }

    /// <summary>Kameraname.</summary>
    public string CameraName => Event.CameraName;

    /// <summary>Datum und Uhrzeit in Ortszeit.</summary>
    public string TimeText => MotionEventList.FormatTime(Event.StartUtc);

    /// <summary>Dauer als Text.</summary>
    public string DurationText => MotionEventList.FormatDuration(Event.StartUtc, Event.EndUtc);

    /// <summary>Ereignis hat einen Clip (Symbol <c>movie</c> in der Liste).</summary>
    public bool HasClip => !string.IsNullOrEmpty(Event.ClipFile);

    /// <summary>Länge des Clips, z. B. <c>0:12</c>; leer ohne Clip.</summary>
    public string ClipLengthText => HasClip ? MotionEventList.FormatClipLength(Event.ClipDurationMs) : "";

    /// <summary>Absoluter Pfad des Ereignisbilds oder <c>null</c>.</summary>
    public string? ImagePath { get; }

    /// <summary>Absoluter Pfad des Vorschaubilds (ersatzweise des Ereignisbilds) oder <c>null</c>.</summary>
    public string? ThumbPath { get; }

    /// <summary>Vorschaubild; beim ersten Lesen startet das Laden, bis dahin <c>null</c>.</summary>
    public ImageSource? Thumbnail
    {
        get
        {
            if (!_thumbnailRequested)
            {
                _thumbnailRequested = true;
                _ = LoadThumbnailAsync();
            }

            return field;
        }

        private set => SetProperty(ref field, value);
    }

    /// <summary>Lädt ein Bild vollständig in den Speicher und gibt die Datei sofort wieder frei.</summary>
    /// <param name="path">Absoluter Pfad.</param>
    /// <param name="decodeWidth">Breite beim Dekodieren in Pixeln, 0 = Originalgröße.</param>
    /// <returns>Eingefrorenes Bild oder <c>null</c>, wenn die Datei fehlt oder kaputt ist.</returns>
    public static BitmapImage? LoadImage(string path, int decodeWidth)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = decodeWidth;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    private async Task LoadThumbnailAsync()
    {
        if (ThumbPath is not { } path)
        {
            return;
        }

        var image = await Task.Run(() => LoadImage(path, 160)).ConfigureAwait(true);
        if (image is not null)
        {
            Thumbnail = image;
        }
    }
}
