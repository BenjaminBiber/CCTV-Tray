using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

public sealed class StreamDialogTextTests
{
    [Theory]
    [InlineData(StreamSessionState.Stopped, "Senden starten")]
    [InlineData(StreamSessionState.Failed, "Senden starten")]
    [InlineData(StreamSessionState.Starting, "Startet…")]
    [InlineData(StreamSessionState.Live, "Senden stoppen")]
    [InlineData(StreamSessionState.Stopping, "Stoppt…")]
    public void ToggleText_MapsState(StreamSessionState state, string expected) =>
        Assert.Equal(expected, StreamDialogText.ToggleText(state));

    [Theory]
    [InlineData(StreamSessionState.Stopped, true, true)]
    [InlineData(StreamSessionState.Stopped, false, false)]
    [InlineData(StreamSessionState.Failed, true, true)]
    [InlineData(StreamSessionState.Starting, true, false)]
    [InlineData(StreamSessionState.Stopping, true, false)]
    [InlineData(StreamSessionState.Live, false, true)]
    public void CanToggle_DependsOnStateAndSource(StreamSessionState state, bool hasSource, bool expected) =>
        Assert.Equal(expected, StreamDialogText.CanToggle(state, hasSource));

    [Fact]
    public void PortBusy_WithSuggestion_NamesBothPorts() =>
        Assert.Equal("Port 47110 ist belegt. Port 47111 ist frei.", StreamDialogText.PortBusy(47110, 47111));

    [Fact]
    public void PortBusy_WithoutSuggestion_NamesPort() =>
        Assert.Equal("Port 47110 ist belegt.", StreamDialogText.PortBusy(47110, null));
}
