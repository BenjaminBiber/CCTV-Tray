using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

public sealed class StreamTrayTextTests
{
    [Theory]
    [InlineData(0, "CCTV Tray – Sendet (0 Zuschauer)")]
    [InlineData(1, "CCTV Tray – Sendet (1 Zuschauer)")]
    [InlineData(12, "CCTV Tray – Sendet (12 Zuschauer)")]
    public void ToolTip_NamesViewers(int viewers, string expected) =>
        Assert.Equal(expected, StreamTrayText.ToolTip(viewers));

    [Theory]
    [InlineData(StreamSessionState.Live, true)]
    [InlineData(StreamSessionState.Starting, false)]
    [InlineData(StreamSessionState.Stopping, false)]
    [InlineData(StreamSessionState.Failed, false)]
    [InlineData(StreamSessionState.Stopped, false)]
    public void ShowsLive_OnlyWhenLive(StreamSessionState state, bool expected) =>
        Assert.Equal(expected, StreamTrayText.ShowsLive(state));

    [Fact]
    public void FailedText_UsesReason() =>
        Assert.Equal("Kamera belegt", StreamTrayText.FailedText("Kamera belegt"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void FailedText_WithoutReason_FallsBackToGeneralSentence(string? reason) =>
        Assert.Equal("Die Sendung ist unerwartet beendet worden.", StreamTrayText.FailedText(reason));
}
