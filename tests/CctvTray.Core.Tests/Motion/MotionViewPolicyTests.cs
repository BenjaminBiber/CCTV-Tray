using CctvTray.Core.Motion;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Time.Testing;

namespace CctvTray.Core.Tests.Motion;

public class MotionViewPolicyTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private MotionSettings _settings = new();
    private bool _busy;

    private MotionViewPolicy Create(bool visible)
    {
        var policy = new MotionViewPolicy(_time, () => _settings, () => _busy);
        if (visible)
        {
            policy.OnFlyoutShown(byUser: false);
        }

        return policy;
    }

    private void Advance(int seconds) => _time.Advance(TimeSpan.FromSeconds(seconds));

    [Fact]
    public void Closed_Motion_OpensWithoutActivationOnCamera()
    {
        var policy = Create(visible: false);

        Assert.Equal(new MotionViewCommand(MotionViewAction.ShowFlyoutNoActivate, A), policy.OnMotionStarted(A));
        Assert.Equal(MotionViewMode.AutoShown, policy.Mode);
    }

    [Fact]
    public void Open_NoInteraction_SwitchesToCamera()
    {
        var policy = Create(visible: true);

        Assert.Equal(new MotionViewCommand(MotionViewAction.SwitchToSingle, A), policy.OnMotionStarted(A));
    }

    [Fact]
    public void Open_InteractionWithin60s_OnlyMarks()
    {
        var policy = Create(visible: true);
        policy.OnUserInteraction();
        Advance(59);

        Assert.Null(policy.OnMotionStarted(A));
        policy.OnMotionEnded(A);
        Advance(1);
        Assert.Equal(MotionViewAction.SwitchToSingle, policy.OnMotionStarted(A)?.Action);
    }

    [Fact]
    public void OpenedByUser_CountsAsInteraction()
    {
        var policy = Create(visible: false);
        policy.OnFlyoutShown(byUser: true);

        Assert.Null(policy.OnMotionStarted(A));
    }

    [Fact]
    public void AutoSwitched_RestoresAfterQuiet()
    {
        var policy = Create(visible: true);
        policy.OnMotionStarted(A);
        Advance(10);
        policy.OnMotionEnded(A);
        Advance(29);
        Assert.Null(policy.Tick());
        Advance(1);

        Assert.Equal(new MotionViewCommand(MotionViewAction.RestorePrevious), policy.Tick());
        Assert.Equal(MotionViewMode.Idle, policy.Mode);
    }

    [Fact]
    public void NoReturnWhileMotionActive()
    {
        var policy = Create(visible: true);
        policy.OnMotionStarted(A);
        Advance(120);

        Assert.Null(policy.Tick());
    }

    [Fact]
    public void AutoShown_ClosesAfterQuiet_ThenCooldownBlocksSameCamera()
    {
        var policy = Create(visible: false);
        policy.OnMotionStarted(A);
        policy.OnFlyoutShown(byUser: false);
        policy.OnMotionEnded(A);
        Advance(30);

        Assert.Equal(new MotionViewCommand(MotionViewAction.HideFlyout), policy.Tick());
        policy.OnFlyoutHidden();

        Advance(119);
        Assert.Null(policy.OnMotionStarted(A));
        policy.OnMotionEnded(A);
        Assert.Equal(MotionViewAction.ShowFlyoutNoActivate, policy.OnMotionStarted(B)?.Action);
    }

    [Fact]
    public void Cooldown_EndsAfter120s()
    {
        var policy = Create(visible: false);
        policy.OnMotionStarted(A);
        policy.OnFlyoutShown(byUser: false);
        policy.OnMotionEnded(A);
        Advance(30);
        policy.Tick();
        policy.OnFlyoutHidden();
        Advance(120);

        Assert.Equal(MotionViewAction.ShowFlyoutNoActivate, policy.OnMotionStarted(A)?.Action);
    }

    [Fact]
    public void OtherCamera_SwitchesOnlyAfterDwell()
    {
        var policy = Create(visible: true);
        policy.OnMotionStarted(A);
        Advance(4);
        Assert.Null(policy.OnMotionStarted(B));
        policy.OnMotionEnded(B);
        Advance(1);

        Assert.Equal(new MotionViewCommand(MotionViewAction.SwitchToSingle, B), policy.OnMotionStarted(B));
        Assert.Equal(B, policy.CurrentCamera);
    }

    [Fact]
    public void AutoShown_OtherCameraAfterDwell_Switches()
    {
        var policy = Create(visible: false);
        policy.OnMotionStarted(A);
        policy.OnFlyoutShown(byUser: false);
        Advance(5);

        Assert.Equal(new MotionViewCommand(MotionViewAction.SwitchToSingle, B), policy.OnMotionStarted(B));
        Assert.Equal(MotionViewMode.AutoShown, policy.Mode);
    }

    [Fact]
    public void Fullscreen_DoesNotOpen()
    {
        _busy = true;
        var policy = Create(visible: false);

        Assert.Null(policy.OnMotionStarted(A));
        Assert.Equal(MotionViewMode.Idle, policy.Mode);
    }

    [Fact]
    public void AutoShown_InteractionPreventsAutoClose()
    {
        var policy = Create(visible: false);
        policy.OnMotionStarted(A);
        policy.OnFlyoutShown(byUser: false);
        policy.OnUserInteraction();
        policy.OnMotionEnded(A);
        Advance(300);

        Assert.Null(policy.Tick());
    }

    [Fact]
    public void AutoShown_PinPreventsAutoClose()
    {
        var policy = Create(visible: false);
        policy.OnMotionStarted(A);
        policy.OnFlyoutShown(byUser: false);
        policy.OnPinned(true);
        policy.OnMotionEnded(A);
        Advance(300);

        Assert.Null(policy.Tick());
    }

    [Fact]
    public void AutoSwitched_InteractionKeepsView()
    {
        var policy = Create(visible: true);
        policy.OnMotionStarted(A);
        policy.OnUserInteraction();
        policy.OnMotionEnded(A);
        Advance(300);

        Assert.Null(policy.Tick());
    }

    [Fact]
    public void AutoOpenOff_DoesNotOpen()
    {
        _settings = new MotionSettings { AutoOpen = false };
        var policy = Create(visible: false);

        Assert.Null(policy.OnMotionStarted(A));
    }

    [Fact]
    public void AutoSwitchOff_DoesNotSwitch()
    {
        _settings = new MotionSettings { AutoSwitch = false };
        var policy = Create(visible: true);

        Assert.Null(policy.OnMotionStarted(A));
    }

    [Fact]
    public void Disabled_NoAction()
    {
        _settings = new MotionSettings { Enabled = false };

        Assert.Null(Create(visible: false).OnMotionStarted(A));
        Assert.Null(Create(visible: true).OnMotionStarted(A));
    }

    [Fact]
    public void HiddenByUser_EndsAutoMode()
    {
        var policy = Create(visible: false);
        policy.OnMotionStarted(A);
        policy.OnFlyoutShown(byUser: false);
        policy.OnFlyoutHidden();
        policy.OnMotionEnded(A);
        Advance(30);

        Assert.Null(policy.Tick());
        Assert.False(policy.FlyoutVisible);
    }
}
