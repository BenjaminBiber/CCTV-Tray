using CctvTray.Core.Placement;
using Microsoft.Extensions.Time.Testing;

namespace CctvTray.Core.Tests.Placement;

public sealed class FlyoutToggleGuardTests
{
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void WithoutDeactivation_DoesNotSuppress()
    {
        var guard = new FlyoutToggleGuard(_time);
        Assert.False(guard.SuppressesOpen());
    }

    [Fact]
    public void ClickRightAfterDeactivation_IsSuppressed()
    {
        var guard = new FlyoutToggleGuard(_time);
        guard.HiddenByDeactivation();
        _time.Advance(TimeSpan.FromMilliseconds(120));
        Assert.True(guard.SuppressesOpen());
    }

    [Fact]
    public void ClickJustBeforeWindowEnds_IsSuppressed()
    {
        var guard = new FlyoutToggleGuard(_time);
        guard.HiddenByDeactivation();
        _time.Advance(TimeSpan.FromMilliseconds(249));
        Assert.True(guard.SuppressesOpen());
    }

    [Fact]
    public void ClickAfterWindow_IsNotSuppressed()
    {
        var guard = new FlyoutToggleGuard(_time);
        guard.HiddenByDeactivation();
        _time.Advance(FlyoutToggleGuard.Window);
        Assert.False(guard.SuppressesOpen());
    }

    [Fact]
    public void SuppressionIsConsumedByFirstClick()
    {
        var guard = new FlyoutToggleGuard(_time);
        guard.HiddenByDeactivation();
        Assert.True(guard.SuppressesOpen());
        Assert.False(guard.SuppressesOpen());
    }

    [Fact]
    public void Reset_ClearsPendingSuppression()
    {
        var guard = new FlyoutToggleGuard(_time);
        guard.HiddenByDeactivation();
        guard.Reset();
        Assert.False(guard.SuppressesOpen());
    }
}
