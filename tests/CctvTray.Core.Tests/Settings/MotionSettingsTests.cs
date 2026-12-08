using System.Text.Json;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Settings;

public class MotionSettingsTests
{
    private static Camera Cam(CameraMotionSettings motion) => new()
    {
        Id = Guid.NewGuid(), Name = "Ziegen", StreamUrl = "https://h.net/hls/cam1/index.m3u8", Motion = motion,
    };

    private static IReadOnlyList<string> Validate(CameraMotionSettings motion) =>
        SettingsValidator.Validate(new AppSettings { Cameras = [Cam(motion)] });

    private static IgnoreZone Zone(double x, double y, double w, double h) => new() { X = x, Y = y, Width = w, Height = h };

    [Fact]
    public void Defaults_MatchSpec()
    {
        var global = new MotionSettings();
        var camera = new CameraMotionSettings();

        Assert.True(global.Enabled);
        Assert.True(global.AutoOpen);
        Assert.True(global.AutoSwitch);
        Assert.Equal(30, global.QuietSeconds);
        Assert.Equal(60, global.InteractionGraceSeconds);
        Assert.Equal(120, global.ReopenCooldownSeconds);
        Assert.Equal(7, global.RetentionDays);
        Assert.Equal(500, global.MaxStorageMb);
        Assert.False(camera.Enabled);
        Assert.Equal(5, camera.Sensitivity);
        Assert.Empty(camera.IgnoreZones);
        Assert.Empty(Validate(camera));
    }

    [Fact]
    public void MissingSections_LoadAsDefaults_WithoutNewSchemaVersion()
    {
        const string json = """
            { "schemaVersion": 2, "cameras": [ { "id": "6f1d2a3e-0c51-4b0e-9a8e-1f2b3c4d5e01", "name": "Ziegen",
              "streamUrl": "https://h.net/hls/cam1/index.m3u8" } ] }
            """;

        var settings = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings)!;

        Assert.Equal(2, AppSettings.CurrentSchemaVersion);
        Assert.Equal(new MotionSettings(), settings.Motion);
        Assert.False(settings.Cameras[0].Motion.Enabled);
        Assert.Equal(5, settings.Cameras[0].Motion.Sensitivity);
        Assert.Empty(SettingsValidator.Validate(settings));
    }

    [Fact]
    public void RoundTrip_KeepsValues()
    {
        var original = new AppSettings
        {
            Cameras = [Cam(new CameraMotionSettings { Enabled = true, Sensitivity = 8, IgnoreZones = [Zone(0, 0, 0.3, 0.08)] })],
            Motion = new MotionSettings { Enabled = false, AutoOpen = false, QuietSeconds = 45, MaxStorageMb = 1000 },
        };

        var json = JsonSerializer.Serialize(original, SettingsJsonContext.Default.AppSettings);
        var loaded = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings)!;

        Assert.Contains("\"ignoreZones\"", json);
        Assert.Equal(original.Motion, loaded.Motion);
        var motion = loaded.Cameras[0].Motion;
        Assert.True(motion.Enabled);
        Assert.Equal(8, motion.Sensitivity);
        Assert.Equal(Zone(0, 0, 0.3, 0.08), Assert.Single(motion.IgnoreZones));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void SensitivityOutOfRange_IsError(int sensitivity)
    {
        Assert.Contains(Validate(new CameraMotionSettings { Sensitivity = sensitivity }), e => e.Contains("sensitivity"));
    }

    [Fact]
    public void EightZones_AreValid_NineAreNot()
    {
        var eight = Enumerable.Range(0, 8).Select(_ => Zone(0, 0, 1, 1)).ToList();

        Assert.Empty(Validate(new CameraMotionSettings { IgnoreZones = eight }));
        Assert.Contains(
            Validate(new CameraMotionSettings { IgnoreZones = [.. eight, Zone(0, 0, 0.1, 0.1)] }),
            e => e.Contains("höchstens 8"));
    }

    [Theory]
    [InlineData(-0.1, 0, 0.5, 0.5)]
    [InlineData(0, 0, 1.1, 0.5)]
    [InlineData(0.6, 0, 0.5, 0.5)]
    [InlineData(0, 0.9, 0.5, 0.2)]
    [InlineData(double.NaN, 0, 0.5, 0.5)]
    public void ZoneOutsideImage_IsError(double x, double y, double w, double h)
    {
        Assert.Contains(Validate(new CameraMotionSettings { IgnoreZones = [Zone(x, y, w, h)] }), e => e.Contains("Ignorier-Zone 1"));
    }

    [Fact]
    public void GlobalOutOfRange_IsError()
    {
        var errors = SettingsValidator.Validate(new AppSettings
        {
            Motion = new MotionSettings { QuietSeconds = 1, RetentionDays = 0, MaxStorageMb = 5 },
        });

        Assert.Contains(errors, e => e.Contains("motion.quietSeconds"));
        Assert.Contains(errors, e => e.Contains("motion.retentionDays"));
        Assert.Contains(errors, e => e.Contains("motion.maxStorageMb"));
    }

    [Fact]
    public void NullSections_AreErrors()
    {
        Assert.Contains(SettingsValidator.Validate(new AppSettings { Motion = null! }), e => e.Contains("„motion“ fehlt"));
        Assert.Contains(Validate(null!), e => e.Contains("„motion“ fehlt"));
    }
}
