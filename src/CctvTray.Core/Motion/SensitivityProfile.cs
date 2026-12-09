namespace CctvTray.Core.Motion;

/// <summary>
/// Schwellen der Bewegungserkennung für eine Empfindlichkeit 1–10 (specs/003 plan.md › MotionDetector).
/// Stückweise linear: 1 = Niedrig (Δ 40 / 3 %), 5 = Standard (Δ 25 / 0,8 %), 10 = Hoch (Δ 12 / 0,1 %).
/// </summary>
/// <param name="PixelThreshold">Mindest-Helligkeitsdifferenz eines Pixels zum Hintergrundmodell (0–255).</param>
/// <param name="MinAreaFraction">Mindestanteil der größten zusammenhängenden Region geänderter Pixel an der ausgewerteten Fläche (0–1).</param>
/// <param name="TrackFrames">
/// Bilder in Folge, über die eine kleine Region zusammenhängend überlappen muss, bevor sie zählt (Schneefilter);
/// 3 nur bei Empfindlichkeit 10 (Entscheidung CCTV-F0005 O1), sonst 2.
/// </param>
public readonly record struct SensitivityProfile(double PixelThreshold, double MinAreaFraction, int TrackFrames = 2)
{
    /// <summary>Kleinste Empfindlichkeit.</summary>
    public const int Min = 1;

    /// <summary>Größte Empfindlichkeit.</summary>
    public const int Max = 10;

    /// <summary>Standard-Empfindlichkeit.</summary>
    public const int Default = 5;

    private static readonly SensitivityProfile Low = new(40, 0.03);
    private static readonly SensitivityProfile Standard = new(25, 0.008);
    private static readonly SensitivityProfile High = new(12, 0.001, 3);

    /// <summary>Liefert die Schwellen zur Empfindlichkeit; Werte außerhalb 1–10 werden begrenzt.</summary>
    /// <param name="sensitivity">Empfindlichkeit 1 (niedrig) bis 10 (hoch).</param>
    /// <returns>Pixel-Schwelle und Mindestfläche.</returns>
    public static SensitivityProfile For(int sensitivity)
    {
        var s = Math.Clamp(sensitivity, Min, Max);
        return s <= Default
            ? Lerp(Low, Standard, (s - Min) / (double)(Default - Min))
            : Lerp(Standard, High, (s - Default) / (double)(Max - Default));
    }

    private static SensitivityProfile Lerp(SensitivityProfile a, SensitivityProfile b, double t) => t >= 1
        ? b
        : new(a.PixelThreshold + ((b.PixelThreshold - a.PixelThreshold) * t),
            a.MinAreaFraction + ((b.MinAreaFraction - a.MinAreaFraction) * t));
}
