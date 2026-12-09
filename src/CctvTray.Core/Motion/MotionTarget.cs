using System.Globalization;
using System.Text;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Motion;

/// <summary>Eine zu überwachende Kamera mit allem, was ihre Analyse-Pipeline braucht.</summary>
/// <param name="CameraId">ID der Kamera.</param>
/// <param name="Name">Name der Kamera.</param>
/// <param name="StreamUrl">Adresse der Playlist.</param>
/// <param name="Sensitivity">Empfindlichkeit 1–10.</param>
/// <param name="IgnoreZones">Ignorier-Zonen.</param>
public sealed record MotionTarget(Guid CameraId, string Name, Uri StreamUrl, int Sensitivity, IReadOnlyList<IgnoreZone> IgnoreZones)
{
    /// <summary>
    /// Gibt an, ob eine laufende Pipeline für <paramref name="other"/> neu starten muss (andere Adresse). Empfindlichkeit
    /// und Zonen übernimmt sie ohne Neustart.
    /// </summary>
    /// <param name="other">Neues Ziel derselben Kamera.</param>
    /// <returns><c>true</c>, wenn sich die Adresse geändert hat.</returns>
    public bool NeedsRestart(MotionTarget other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return other.StreamUrl.AbsoluteUri != StreamUrl.AbsoluteUri;
    }

    /// <summary>
    /// Fingerabdruck der Erkennungswerte (Adresse, Empfindlichkeit, Zonen); weicht er ab, wird die Pipeline neu
    /// gestartet (<see cref="NeedsRestart"/>) oder neu eingestellt. Der Name gehört nicht dazu; er wird beim Ereignis frisch gelesen.
    /// </summary>
    public string Signature
    {
        get
        {
            var builder = new StringBuilder();
            builder.Append(StreamUrl.AbsoluteUri).Append('|').Append(Sensitivity.ToString(CultureInfo.InvariantCulture));
            foreach (var zone in IgnoreZones)
            {
                builder.Append('|').Append(string.Create(CultureInfo.InvariantCulture, $"{zone.X:R},{zone.Y:R},{zone.Width:R},{zone.Height:R}"));
            }

            return builder.ToString();
        }
    }

    /// <summary>
    /// Kameras, die überwacht werden: globaler Schalter an, Kamera aktiv, Erkennung an und gültige http(s)-Adresse.
    /// </summary>
    /// <param name="settings">Einstellungen.</param>
    /// <returns>Ziele in der Reihenfolge der Kameraliste; leer bei ausgeschaltetem globalem Schalter.</returns>
    public static IReadOnlyList<MotionTarget> From(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Motion.Enabled)
        {
            return [];
        }

        var targets = new List<MotionTarget>();
        foreach (var camera in settings.Cameras)
        {
            if (!camera.Enabled || !camera.Motion.Enabled
                || !Uri.TryCreate(camera.StreamUrl, UriKind.Absolute, out var url)
                || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
            {
                continue;
            }

            targets.Add(new MotionTarget(camera.Id, camera.Name, url, camera.Motion.Sensitivity, camera.Motion.IgnoreZones));
        }

        return targets;
    }
}
