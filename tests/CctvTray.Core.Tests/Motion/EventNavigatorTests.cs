using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public sealed class EventNavigatorTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid CamA = Guid.NewGuid();
    private static readonly Guid CamB = Guid.NewGuid();

    private static MotionEvent Event(Guid camera, int minutes) =>
        new() { Id = Guid.NewGuid(), CameraId = camera, CameraName = "X", StartUtc = T0.AddMinutes(minutes) };

    [Fact]
    public void Next_And_Previous_FollowListOrder_WithoutWrap()
    {
        var list = MotionEventList.Apply([Event(CamA, 1), Event(CamA, 3), Event(CamA, 2)], null);

        Assert.Equal(list[1], EventNavigator.Next(list, list[0].Id));
        Assert.Null(EventNavigator.Next(list, list[2].Id));
        Assert.Equal(list[1], EventNavigator.Previous(list, list[2].Id));
        Assert.Null(EventNavigator.Previous(list, list[0].Id));
    }

    [Fact]
    public void Next_RespectsCameraFilter()
    {
        var a1 = Event(CamA, 1);
        var b2 = Event(CamB, 2);
        var a3 = Event(CamA, 3);
        var list = MotionEventList.Apply([a1, b2, a3], CamA);

        Assert.Equal(a1, EventNavigator.Next(list, a3.Id));
    }

    [Fact]
    public void Next_UnknownEvent_IsNull()
    {
        Assert.Null(EventNavigator.Next([Event(CamA, 1)], Guid.NewGuid()));
    }

    [Fact]
    public void AfterDelete_TakesNext_ElseNull()
    {
        var list = MotionEventList.Apply([Event(CamA, 1), Event(CamA, 2)], null);

        Assert.Equal(list[1], EventNavigator.AfterDelete(list, list[0].Id));
        Assert.Null(EventNavigator.AfterDelete(list, list[1].Id));
    }
}
