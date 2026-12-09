using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public sealed class MotionEventListTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid CamA = Guid.NewGuid();
    private static readonly Guid CamB = Guid.NewGuid();

    private static MotionEvent Event(Guid camera, string name, int minutes, DateTimeOffset? end = null) =>
        new() { Id = Guid.NewGuid(), CameraId = camera, CameraName = name, StartUtc = T0.AddMinutes(minutes), EndUtc = end };

    [Fact]
    public void Apply_SortsNewestFirst()
    {
        var list = MotionEventList.Apply([Event(CamA, "A", 1), Event(CamB, "B", 5), Event(CamA, "A", 3)], null);
        Assert.Equal([5, 3, 1], list.Select(e => (int)(e.StartUtc - T0).TotalMinutes));
    }

    [Fact]
    public void Apply_FiltersByCamera()
    {
        var list = MotionEventList.Apply([Event(CamA, "A", 1), Event(CamB, "B", 5), Event(CamA, "A", 3)], CamA);
        Assert.Equal(2, list.Count);
        Assert.All(list, e => Assert.Equal(CamA, e.CameraId));
    }

    [Fact]
    public void Upsert_ReplacesEventWithSameId()
    {
        var start = Event(CamA, "A", 1);
        var list = MotionEventList.Upsert([start, Event(CamB, "B", 0)], start with { EndUtc = T0.AddMinutes(2) });
        Assert.Equal(2, list.Count);
        Assert.Equal(T0.AddMinutes(2), list[0].EndUtc);
    }

    [Fact]
    public void Upsert_AddsNewEventOnTop()
    {
        var list = MotionEventList.Upsert([Event(CamA, "A", 1)], Event(CamB, "B", 9));
        Assert.Equal(CamB, list[0].CameraId);
    }

    [Fact]
    public void Cameras_UsesLatestNameSorted()
    {
        var cameras = MotionEventList.Cameras([Event(CamA, "Zaun alt", 1), Event(CamA, "Zaun", 4), Event(CamB, "Hof", 2)]);
        Assert.Equal(["Hof", "Zaun"], cameras.Select(c => c.Value));
        Assert.Equal(CamA, cameras[1].Key);
    }

    [Theory]
    [InlineData(0, "0 s")]
    [InlineData(12.4, "12 s")]
    [InlineData(185, "3 min 05 s")]
    [InlineData(3720, "1 h 02 min")]
    [InlineData(-5, "0 s")]
    public void FormatDuration_Texts(double seconds, string expected) =>
        Assert.Equal(expected, MotionEventList.FormatDuration(T0, T0.AddSeconds(seconds)));

    [Fact]
    public void FormatDuration_WithoutEnd_IsRunning() =>
        Assert.Equal(MotionEventList.RunningText, MotionEventList.FormatDuration(T0, null));

    [Fact]
    public void FormatTime_UsesGivenZone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Plus1", TimeSpan.FromHours(1), "Plus1", "Plus1");
        Assert.Equal("08.12.2026 13:00:00", MotionEventList.FormatTime(T0, zone));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(12_400L, "0:12")]
    [InlineData(75_000L, "1:15")]
    public void FormatClipLength_MinutesSeconds(long? ms, string expected) =>
        Assert.Equal(expected, MotionEventList.FormatClipLength(ms));
}
