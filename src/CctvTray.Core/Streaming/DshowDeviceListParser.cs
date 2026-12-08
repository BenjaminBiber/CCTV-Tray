using System.Text.RegularExpressions;

namespace CctvTray.Core.Streaming;

/// <summary>Liest die Geräteliste aus der Ausgabe von <c>ffmpeg -list_devices true -f dshow -i dummy</c>.</summary>
public static partial class DshowDeviceListParser
{
    /// <summary>Zerlegt die stderr-Ausgabe von ffmpeg in Geräte.</summary>
    /// <param name="output">Ausgabe von ffmpeg (stderr), beliebige Zeilenenden.</param>
    /// <returns>Geräte in der Reihenfolge der Ausgabe; ohne Doppelte (gleicher Name und Art).</returns>
    public static IReadOnlyList<CaptureDevice> Parse(string? output)
    {
        var devices = new List<CaptureDevice>();
        if (string.IsNullOrEmpty(output))
        {
            return devices;
        }

        // Ältere ffmpeg-Versionen gliedern nach Überschriften statt „(video)“/„(audio)“ hinter dem Namen.
        CaptureDeviceKind? section = null;
        foreach (var rawLine in output.Split('\n'))
        {
            var line = Prefix().Replace(rawLine.TrimEnd('\r'), "").Trim();

            if (line.StartsWith("DirectShow video devices", StringComparison.OrdinalIgnoreCase))
            {
                section = CaptureDeviceKind.Video;
                continue;
            }

            if (line.StartsWith("DirectShow audio devices", StringComparison.OrdinalIgnoreCase))
            {
                section = CaptureDeviceKind.Audio;
                continue;
            }

            var alternative = Alternative().Match(line);
            if (alternative.Success)
            {
                if (devices.Count > 0 && devices[^1].AlternativeName is null)
                {
                    devices[^1] = devices[^1] with { AlternativeName = alternative.Groups["name"].Value };
                }

                continue;
            }

            var device = Device().Match(line);
            if (!device.Success)
            {
                continue;
            }

            var kind = device.Groups["kind"].Value.ToLowerInvariant() switch
            {
                "" => section,
                var k when k.Contains("video", StringComparison.Ordinal) => CaptureDeviceKind.Video,
                var k when k.Contains("audio", StringComparison.Ordinal) => CaptureDeviceKind.Audio,
                _ => null,
            };
            var name = device.Groups["name"].Value;
            if (kind is null || name.Length == 0 || devices.Exists(d => d.Name == name && d.Kind == kind))
            {
                continue;
            }

            devices.Add(new CaptureDevice(name, kind.Value));
        }

        return devices;
    }

    [GeneratedRegex(@"^\[[^\]]*\]\s*")]
    private static partial Regex Prefix();

    [GeneratedRegex("^\"(?<name>.*)\"\\s*(?:\\((?<kind>[a-z, ]+)\\))?$", RegexOptions.IgnoreCase)]
    private static partial Regex Device();

    [GeneratedRegex("^Alternative name \"(?<name>.*)\"$", RegexOptions.IgnoreCase)]
    private static partial Regex Alternative();
}
