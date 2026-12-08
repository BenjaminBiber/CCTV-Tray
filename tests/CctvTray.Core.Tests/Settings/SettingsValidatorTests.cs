using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Settings;

public class SettingsValidatorTests
{
    private static Camera Cam(string url, Guid? id = null, string name = "Hof") =>
        new() { Id = id ?? Guid.NewGuid(), Name = name, StreamUrl = url };

    [Fact]
    public void Defaults_AreValid()
    {
        Assert.Empty(SettingsValidator.Validate(new AppSettings()));
    }

    [Fact]
    public void DuplicateStreamUrlAfterNormalization_IsError()
    {
        var settings = new AppSettings
        {
            Cameras =
            [
                Cam("https://h.net/hls/cam1/index.m3u8?session=a"),
                Cam("https://h.net/hls/cam1/index.m3u8?session=b"),
            ],
        };

        Assert.Contains(SettingsValidator.Validate(settings), e => e.Contains("bereits konfiguriert"));
    }

    [Fact]
    public void DuplicateId_IsError()
    {
        var id = Guid.NewGuid();
        var settings = new AppSettings { Cameras = [Cam("https://a/1.m3u8", id), Cam("https://a/2.m3u8", id)] };

        Assert.Contains(SettingsValidator.Validate(settings), e => e.Contains("doppelt"));
    }

    [Fact]
    public void MoreThan32Cameras_IsError()
    {
        var cameras = Enumerable.Range(0, 33).Select(i => Cam($"https://a/{i}.m3u8")).ToList();

        Assert.Contains(SettingsValidator.Validate(new AppSettings { Cameras = cameras }), e => e.Contains("höchstens 32"));
        Assert.Empty(SettingsValidator.Validate(new AppSettings { Cameras = cameras[..32] }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345678901234567890123456789012345678901")]
    public void InvalidName_IsError(string name)
    {
        Assert.NotEmpty(SettingsValidator.Validate(new AppSettings { Cameras = [Cam("https://a/1.m3u8", name: name)] }));
    }

    [Theory]
    [InlineData("ftp://a/1.m3u8")]
    [InlineData("relative/1.m3u8")]
    [InlineData("")]
    public void InvalidStreamUrl_IsError(string url)
    {
        Assert.NotEmpty(SettingsValidator.Validate(new AppSettings { Cameras = [Cam(url)] }));
    }

    [Fact]
    public void InvalidSourcePageUrl_IsError()
    {
        var camera = Cam("https://a/1.m3u8") with { SourcePageUrl = "kein-link" };

        Assert.NotEmpty(SettingsValidator.Validate(new AppSettings { Cameras = [camera] }));
    }

    [Theory]
    [InlineData(-1, 30, 10, 10, false)]
    [InlineData(0, 5, 5, 3, true)]
    [InlineData(600, 300, 60, 120, true)]
    [InlineData(601, 30, 10, 10, false)]
    [InlineData(60, 4, 10, 10, false)]
    [InlineData(60, 301, 10, 10, false)]
    [InlineData(60, 30, 4, 10, false)]
    [InlineData(60, 30, 61, 10, false)]
    [InlineData(60, 30, 10, 2, false)]
    [InlineData(60, 30, 10, 121, false)]
    public void PlaybackBounds(int grace, int retry, int stall, int sequencer, bool valid)
    {
        var settings = new AppSettings
        {
            Playback = new PlaybackSettings
            {
                GraceSeconds = grace, RetrySeconds = retry, StallSeconds = stall, SequencerSeconds = sequencer,
            },
        };

        Assert.Equal(valid, SettingsValidator.Validate(settings).Count == 0);
    }

    [Theory]
    [InlineData(319.9, false)]
    [InlineData(320, true)]
    [InlineData(5000, true)]
    public void FlyoutWidth_OnlyLowerBound(double width, bool valid)
    {
        var settings = new AppSettings { Flyout = new FlyoutSettings { WidthDip = width } };

        Assert.Equal(valid, SettingsValidator.Validate(settings).Count == 0);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("Ctrl+Alt+K", true)]
    [InlineData("Win+F12", true)]
    [InlineData("Ctrl+", false)]
    [InlineData("K", false)]
    [InlineData("Ctrl+F13", false)]
    [InlineData("ctrl+k", false)]
    public void Hotkey(string hotkey, bool valid)
    {
        Assert.Equal(valid, SettingsValidator.Validate(new AppSettings { Hotkey = hotkey }).Count == 0);
    }

    [Fact]
    public void SnapshotFolder_MustBeAbsolute()
    {
        Assert.NotEmpty(SettingsValidator.Validate(new AppSettings { SnapshotFolder = "Bilder" }));
        Assert.Empty(SettingsValidator.Validate(new AppSettings { SnapshotFolder = @"C:\Bilder" }));
    }

    [Fact]
    public void HigherSchemaVersion_IsError()
    {
        Assert.NotEmpty(SettingsValidator.Validate(new AppSettings { SchemaVersion = 2 }));
    }
}
