using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public sealed class ExportNamesTests
{
    [Fact]
    public void SuggestStem_SanitizesCameraAndFormatsTime()
    {
        Assert.Equal("Hof_1_2026-12-08_07-05-09", ExportNames.SuggestStem("Hof/1", new DateTime(2026, 12, 8, 7, 5, 9)));
    }

    [Theory]
    [InlineData(@"C:\x\clip.mp4")]
    [InlineData(@"C:\x\clip.JPG")]
    [InlineData(@"C:\x\clip.jpeg")]
    [InlineData(@"C:\x\clip")]
    public void Targets_ShareStem(string chosen)
    {
        var (video, image) = ExportNames.Targets(chosen);

        Assert.Equal(@"C:\x\clip.mp4", video);
        Assert.Equal(@"C:\x\clip.jpg", image);
    }

    [Fact]
    public void Targets_KeepsOtherDotsInName()
    {
        Assert.Equal(@"C:\x\a.b.mp4", ExportNames.Targets(@"C:\x\a.b").Video);
    }
}
