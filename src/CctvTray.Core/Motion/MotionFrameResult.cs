namespace CctvTray.Core.Motion;

/// <summary>Ergebnis der Analyse eines Frames.</summary>
/// <param name="Active">Bewegung läuft (zwischen <see cref="MotionTransition.MotionStarted"/> und <see cref="MotionTransition.MotionEnded"/>).</param>
/// <param name="Fraction">Anteil der größten zusammenhängenden Region geänderter Pixel an der ausgewerteten Fläche (0–1); beim Lichtwechsel der Anteil aller geänderten Pixel.</param>
/// <param name="Box">Umschließendes Rechteck der größten Region; <c>null</c>, wenn keine.</param>
/// <param name="Transition">Durch diesen Frame ausgelöster Wechsel.</param>
/// <param name="LightChange">Der Frame wurde als Lichtwechsel erkannt und das Modell neu aufgebaut.</param>
/// <param name="WarmingUp">Der Detektor ist in der Aufwärmphase bzw. Sperre und meldet nichts.</param>
public readonly record struct MotionFrameResult(
    bool Active,
    double Fraction,
    MotionBox? Box,
    MotionTransition Transition,
    bool LightChange,
    bool WarmingUp);
