using CctvTray.Core.Updates;

namespace CctvTray.Core.Tests.Updates;

public sealed class UpdateScheduleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NeverChecked_IsDue() => Assert.True(UpdateSchedule.IsDue(null, Now));

    [Fact]
    public void CheckedOneHourAgo_IsNotDue() => Assert.False(UpdateSchedule.IsDue(Now.AddHours(-1), Now));

    [Fact]
    public void CheckedExactly24HoursAgo_IsDue() => Assert.True(UpdateSchedule.IsDue(Now.AddHours(-24), Now));

    [Fact]
    public void CheckedTwoDaysAgo_IsDue() => Assert.True(UpdateSchedule.IsDue(Now.AddDays(-2), Now));

    [Fact]
    public void CheckInFuture_IsDue() => Assert.True(UpdateSchedule.IsDue(Now.AddHours(3), Now));
}
