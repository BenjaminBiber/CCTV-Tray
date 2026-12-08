using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

public sealed class PortSuggesterTests
{
    [Fact]
    public void NextFree_ReturnsFollowingPort() =>
        Assert.Equal(47111, PortSuggester.NextFree(47110, _ => true));

    [Fact]
    public void NextFree_SkipsBusyPorts() =>
        Assert.Equal(47113, PortSuggester.NextFree(47110, p => p >= 47113));

    [Fact]
    public void NextFree_WrapsAtMaxPort() =>
        Assert.Equal(1024, PortSuggester.NextFree(65535, _ => true));

    [Fact]
    public void NextFree_NoneFree_ReturnsNull() =>
        Assert.Null(PortSuggester.NextFree(47110, _ => false));

    [Fact]
    public void NextFree_ChecksAtMostMaxAttempts()
    {
        var checkedPorts = 0;
        PortSuggester.NextFree(47110, _ => { checkedPorts++; return false; });
        Assert.Equal(PortSuggester.MaxAttempts, checkedPorts);
    }
}
