using CctvTray.Core.Bridge;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Bridge;

public class ConfigMessageFactoryTests
{
    private static Camera Camera(string name, bool enabled = true) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        StreamUrl = $"https://example.com/{name}.m3u8",
        Enabled = enabled,
    };

    [Fact]
    public void ChannelsCountOnlyEnabledCamerasInListOrder()
    {
        var a = Camera("a");
        var off = Camera("off", enabled: false);
        var b = Camera("b");
        var settings = new AppSettings { Cameras = [a, off, b] };

        var message = ConfigMessageFactory.Create(settings);

        Assert.Equal(
            [new BridgeCamera(1, a.Id, "a", a.StreamUrl), new BridgeCamera(2, b.Id, "b", b.StreamUrl)],
            message.Cameras);
    }

    [Fact]
    public void TakesAppearanceAndPlaybackFromSettings()
    {
        var settings = new AppSettings
        {
            Appearance = new AppearanceSettings { ColorLook = ColorLook.BlackWhite, Scanlines = false },
            Playback = new PlaybackSettings { RetrySeconds = 45 },
        };

        var message = ConfigMessageFactory.Create(settings);

        Assert.Same(settings.Appearance, message.Appearance);
        Assert.Same(settings.Playback, message.Playback);
        Assert.Empty(message.Cameras);
    }
}
