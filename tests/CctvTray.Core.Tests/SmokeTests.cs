using CctvTray.Core;

namespace CctvTray.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void CoreAssemblyHasExpectedName()
    {
        Assert.Equal("CctvTray.Core", typeof(AssemblyMarker).Assembly.GetName().Name);
    }
}
