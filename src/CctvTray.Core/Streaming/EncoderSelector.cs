using System.Text.RegularExpressions;

namespace CctvTray.Core.Streaming;

/// <summary>
/// Wählt den H.264-Encoder: der erste aus <see cref="Candidates"/>, den ffmpeg kennt und dessen Probe gelingt
/// (specs/002-eigener-stream/plan.md › Encoder-Wahl).
/// </summary>
public static partial class EncoderSelector
{
    /// <summary>Kandidaten in Reihenfolge der Bevorzugung: Hardware (NVIDIA, Intel, AMD), Media Foundation, OpenH264.</summary>
    public static IReadOnlyList<string> Candidates { get; } = ["h264_nvenc", "h264_qsv", "h264_amf", "h264_mf", "libopenh264"];

    /// <summary>Liest die Encoder-Namen aus der Ausgabe von <c>ffmpeg -hide_banner -encoders</c>.</summary>
    /// <param name="output">stdout von ffmpeg.</param>
    /// <returns>Alle gelisteten Encoder-Namen.</returns>
    public static IReadOnlySet<string> ParseEncoders(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var result = new HashSet<string>(StringComparer.Ordinal);
        var afterSeparator = false;
        foreach (var line in output.Split('\n'))
        {
            if (!afterSeparator)
            {
                afterSeparator = line.Trim().StartsWith("---", StringComparison.Ordinal);
                continue;
            }

            var match = EncoderLineRegex().Match(line);
            if (match.Success)
            {
                result.Add(match.Groups["name"].Value);
            }
        }

        return result;
    }

    /// <summary>Die verfügbaren Kandidaten in Reihenfolge der Bevorzugung.</summary>
    /// <param name="available">Encoder, die ffmpeg kennt.</param>
    /// <returns>Gefilterte Kandidatenliste.</returns>
    public static IReadOnlyList<string> Order(IEnumerable<string> available)
    {
        ArgumentNullException.ThrowIfNull(available);
        var set = available as IReadOnlySet<string> ?? available.ToHashSet(StringComparer.Ordinal);
        return Candidates.Where(set.Contains).ToList();
    }

    /// <summary>Prüft die verfügbaren Kandidaten der Reihe nach und liefert den ersten, dessen Probe gelingt.</summary>
    /// <param name="available">Encoder, die ffmpeg kennt.</param>
    /// <param name="probe">Probe, ob ein Encoder auf diesem Rechner läuft.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Der gewählte Encoder oder <c>null</c>, wenn keiner läuft.</returns>
    public static async Task<string?> SelectAsync(
        IEnumerable<string> available,
        Func<string, CancellationToken, Task<bool>> probe,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(probe);
        foreach (var encoder in Order(available))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await probe(encoder, cancellationToken).ConfigureAwait(false))
            {
                return encoder;
            }
        }

        return null;
    }

    [GeneratedRegex(@"^\s*[VAS][.A-Z]{5}\s+(?<name>\S+)", RegexOptions.CultureInvariant)]
    private static partial Regex EncoderLineRegex();
}
