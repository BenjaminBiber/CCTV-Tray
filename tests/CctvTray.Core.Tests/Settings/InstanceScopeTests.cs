using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Settings;

public class InstanceScopeTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Suffix_WithoutHome_IsEmpty(string? home)
    {
        Assert.Equal("", InstanceScope.Suffix(home));
    }

    [Fact]
    public void Suffix_SameFolder_IgnoresCaseAndTrailingSlash()
    {
        Assert.Equal(InstanceScope.Suffix(@"C:\Temp\A"), InstanceScope.Suffix(@"c:\temp\a\"));
    }

    [Fact]
    public void Suffix_DifferentFolders_Differ()
    {
        var a = InstanceScope.Suffix(@"C:\Temp\A");

        Assert.Matches("^-[0-9A-F]{16}$", a);
        Assert.NotEqual(a, InstanceScope.Suffix(@"C:\Temp\B"));
    }
}
