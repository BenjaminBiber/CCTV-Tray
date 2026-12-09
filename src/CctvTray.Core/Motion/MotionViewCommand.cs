namespace CctvTray.Core.Motion;

/// <summary>Befehl der <see cref="MotionViewPolicy"/> an Flyout und Web-Oberfläche.</summary>
/// <param name="Action">Was zu tun ist.</param>
/// <param name="CameraId">Kamera bei <see cref="MotionViewAction.ShowFlyoutNoActivate"/> und <see cref="MotionViewAction.SwitchToSingle"/>, sonst <c>null</c>.</param>
public sealed record MotionViewCommand(MotionViewAction Action, Guid? CameraId = null);
