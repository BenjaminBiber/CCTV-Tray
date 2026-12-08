using CctvTray.Core.Discovery;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Discovery;

public class DiscoveryResultsTests
{
    [Fact]
    public void Build_MarksConfiguredStreams_AndDeselectsThem()
    {
        var existing = new Camera
        {
            Id = Guid.NewGuid(),
            Name = "Hof",
            StreamUrl = "https://HOFKAMERA.example/hls/cam1/index.m3u8?session=abc",
        };

        var results = DiscoveryResults.Build(
            [
                new ClassifiedStream(new Uri("https://hofkamera.example/hls/cam1/index.m3u8"), true),
                new ClassifiedStream(new Uri("https://hofkamera.example/hls/cam2/index.m3u8"), true),
            ],
            "Live-Kameras",
            [existing]);

        Assert.Collection(
            results,
            first =>
            {
                Assert.Equal("https://hofkamera.example/hls/cam1/index.m3u8", first.StreamUrl);
                Assert.Equal("Cam1", first.SuggestedName);
                Assert.True(first.IsMaster);
                Assert.True(first.AlreadyConfigured);
                Assert.False(first.Selected);
            },
            second =>
            {
                Assert.Equal("Cam2", second.SuggestedName);
                Assert.False(second.AlreadyConfigured);
                Assert.True(second.Selected);
            });
    }

    [Fact]
    public void Build_IgnoresInvalidExistingUrls()
    {
        var existing = new Camera { Id = Guid.NewGuid(), Name = "Kaputt", StreamUrl = "kein url" };

        var result = Assert.Single(DiscoveryResults.Build(
            [new ClassifiedStream(new Uri("https://h.example/hls/cam1/index.m3u8"), false)], null, [existing]));

        Assert.False(result.AlreadyConfigured);
    }

    [Fact]
    public void ToCameras_SkipsDuplicates_AndSetsSourcePage()
    {
        var existing = new Camera { Id = Guid.NewGuid(), Name = "Hof", StreamUrl = "https://h.example/hls/cam1/index.m3u8" };
        var picked = new[]
        {
            new DiscoveryPick("https://h.example/hls/cam1/index.m3u8?session=x", "Doppelt"),
            new DiscoveryPick("https://h.example/hls/cam2/index.m3u8", "  Cam2 "),
            new DiscoveryPick("https://h.example/hls/cam2/index.m3u8?cookieCheck=1", "Cam2 nochmal"),
        };

        var cameras = DiscoveryResults.ToCameras(picked, new Uri("https://h.example/"), [existing]);

        var camera = Assert.Single(cameras);
        Assert.Equal("Cam2", camera.Name);
        Assert.Equal("https://h.example/hls/cam2/index.m3u8", camera.StreamUrl);
        Assert.Equal("https://h.example/", camera.SourcePageUrl);
        Assert.True(camera.Enabled);
        Assert.NotEqual(Guid.Empty, camera.Id);
    }
}
