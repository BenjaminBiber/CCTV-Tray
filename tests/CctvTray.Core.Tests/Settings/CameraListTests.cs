using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Settings;

public class CameraListTests
{
    private static Camera Cam(string name, bool enabled = true, string? url = null) =>
        new() { Id = Guid.NewGuid(), Name = name, StreamUrl = url ?? $"https://h.net/{name}.m3u8", Enabled = enabled };

    [Fact]
    public void Channels_SkipDisabledCameras()
    {
        var channels = CameraList.Channels([Cam("a"), Cam("b", enabled: false), Cam("c")]);

        Assert.Equal([1, null, 2], channels);
    }

    [Fact]
    public void Move_Up_SwapsWithPrevious_AndChangesChannels()
    {
        var a = Cam("a");
        var b = Cam("b");

        var moved = CameraList.Move([a, b], 1, -1);

        Assert.Equal([b, a], moved);
        Assert.Equal([1, 2], CameraList.Channels(moved));
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    public void Move_AtEdge_KeepsOrder(int index, int offset)
    {
        var a = Cam("a");
        var b = Cam("b");

        Assert.Equal([a, b], CameraList.Move([a, b], index, offset));
    }

    [Fact]
    public void ExceedsGrid_OnlyAboveNineEnabled()
    {
        var nine = Enumerable.Range(1, 9).Select(i => Cam($"c{i}")).ToList();

        Assert.False(CameraList.ExceedsGrid(nine));
        Assert.False(CameraList.ExceedsGrid([.. nine, Cam("off", enabled: false)]));
        Assert.True(CameraList.ExceedsGrid([.. nine, Cam("ten")]));
    }

    [Theory]
    [InlineData("", "https://h.net/x.m3u8", "Name")]
    [InlineData("Hof", "ftp://h.net/x.m3u8", "Stream-URL")]
    [InlineData("Hof", "nur text", "Stream-URL")]
    public void ValidateEntry_RejectsInvalidInput(string name, string url, string expected)
    {
        Assert.Contains(CameraList.ValidateEntry(name, url, []), e => e.Contains(expected));
    }

    [Fact]
    public void ValidateEntry_RejectsNameLongerThan40()
    {
        Assert.NotEmpty(CameraList.ValidateEntry(new string('x', 41), "https://h.net/x.m3u8", []));
    }

    [Fact]
    public void ValidateEntry_RejectsDuplicateUrlAfterNormalization()
    {
        var other = Cam("a", url: "https://h.net/hls/cam1/index.m3u8?session=a");

        var errors = CameraList.ValidateEntry("b", "https://h.net/hls/cam1/index.m3u8?session=b", [other]);

        Assert.Contains(errors, e => e.Contains("bereits"));
    }

    [Fact]
    public void ValidateEntry_AcceptsValidEntry()
    {
        Assert.Empty(CameraList.ValidateEntry(" Hof ", "http://192.168.1.20:8888/cam/index.m3u8", [Cam("a")]));
    }
}
