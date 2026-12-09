using CctvTray.Core.Motion;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Motion;

public class MotionTargetTests
{
    private static Camera Cam(string url, bool motion = true, bool enabled = true, int sensitivity = 5, IgnoreZone[]? zones = null) => new()
    {
        Id = Guid.NewGuid(),
        Name = "CAM " + url,
        StreamUrl = url,
        Enabled = enabled,
        Motion = new CameraMotionSettings { Enabled = motion, Sensitivity = sensitivity, IgnoreZones = zones ?? [] },
    };

    [Fact]
    public void From_TakesOnlyEnabledCamerasWithMotion()
    {
        var on = Cam("https://a.test/1.m3u8");
        var settings = new AppSettings
        {
            Cameras = [on, Cam("https://a.test/2.m3u8", motion: false), Cam("https://a.test/3.m3u8", enabled: false), Cam("not a url")],
        };

        var targets = MotionTarget.From(settings);

        var target = Assert.Single(targets);
        Assert.Equal(on.Id, target.CameraId);
        Assert.Equal(on.Name, target.Name);
        Assert.Equal(new Uri(on.StreamUrl), target.StreamUrl);
    }

    [Fact]
    public void From_GlobalSwitchOff_ReturnsNothing()
    {
        var settings = new AppSettings
        {
            Cameras = [Cam("https://a.test/1.m3u8")],
            Motion = new MotionSettings { Enabled = false },
        };

        Assert.Empty(MotionTarget.From(settings));
    }

    [Fact]
    public void Signature_ChangesWithUrlSensitivityAndZones_NotWithName()
    {
        var camera = Cam("https://a.test/1.m3u8");
        var baseline = Signature(camera);

        Assert.Equal(baseline, Signature(camera with { Name = "Neu" }));
        Assert.NotEqual(baseline, Signature(camera with { StreamUrl = "https://a.test/2.m3u8" }));
        Assert.NotEqual(baseline, Signature(camera with { Motion = camera.Motion with { Sensitivity = 7 } }));
        Assert.NotEqual(baseline, Signature(camera with
        {
            Motion = camera.Motion with { IgnoreZones = [new IgnoreZone { Width = 0.5, Height = 0.5 }] },
        }));
    }

    [Fact]
    public void NeedsRestart_OnlyForNewUrl()
    {
        var camera = Cam("https://a.test/1.m3u8");
        var target = Target(camera);

        Assert.False(target.NeedsRestart(Target(camera with { Motion = camera.Motion with { Sensitivity = 9 } })));
        Assert.False(target.NeedsRestart(Target(camera with
        {
            Motion = camera.Motion with { IgnoreZones = [new IgnoreZone { Width = 0.5, Height = 0.5 }] },
        })));
        Assert.True(target.NeedsRestart(Target(camera with { StreamUrl = "https://a.test/2.m3u8" })));
    }

    private static MotionTarget Target(Camera camera) =>
        Assert.Single(MotionTarget.From(new AppSettings { Cameras = [camera] }));

    private static string Signature(Camera camera) =>
        Assert.Single(MotionTarget.From(new AppSettings { Cameras = [camera] })).Signature;
}
