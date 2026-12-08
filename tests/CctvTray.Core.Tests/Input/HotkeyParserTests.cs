using CctvTray.Core.Input;

namespace CctvTray.Core.Tests.Input;

public sealed class HotkeyParserTests
{
    [Fact]
    public void CtrlAltK_IsParsed()
    {
        Assert.True(HotkeyParser.TryParse("Ctrl+Alt+K", out var hotkey));
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Alt, hotkey.Modifiers);
        Assert.Equal(0x4B, hotkey.VirtualKey);
        Assert.False(hotkey.IsEmpty);
    }

    [Fact]
    public void ModifierOrder_DoesNotMatter()
    {
        Assert.True(HotkeyParser.TryParse("Alt+Ctrl+K", out var a));
        Assert.True(HotkeyParser.TryParse("Ctrl+Alt+K", out var b));
        Assert.Equal(b, a);
    }

    [Fact]
    public void WinF12_IsParsed()
    {
        Assert.True(HotkeyParser.TryParse("Win+F12", out var hotkey));
        Assert.Equal(HotkeyModifiers.Win, hotkey.Modifiers);
        Assert.Equal(0x7B, hotkey.VirtualKey);
    }

    [Fact]
    public void Digit_IsParsed()
    {
        Assert.True(HotkeyParser.TryParse("Shift+Ctrl+5", out var hotkey));
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Shift, hotkey.Modifiers);
        Assert.Equal(0x35, hotkey.VirtualKey);
    }

    [Fact]
    public void EmptyString_MeansOff()
    {
        Assert.True(HotkeyParser.TryParse("", out var hotkey));
        Assert.True(hotkey.IsEmpty);
        Assert.Equal("", hotkey.ToString());
    }

    [Theory]
    [InlineData("K")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+Ctrl+K")]
    [InlineData("Ctrl+K+L")]
    [InlineData("Hyper+K")]
    [InlineData("Ctrl+F13")]
    [InlineData("Ctrl+ä")]
    [InlineData(" Ctrl+K")]
    [InlineData(null)]
    public void InvalidCombinations_AreRejected(string? text)
    {
        Assert.False(HotkeyParser.TryParse(text, out _));
    }

    [Theory]
    [InlineData("Ctrl+Alt+K", "Ctrl+Alt+K")]
    [InlineData("Alt+Ctrl+K", "Ctrl+Alt+K")]
    [InlineData("Win+Shift+F1", "Shift+Win+F1")]
    [InlineData("Ctrl+Alt+Shift+Win+0", "Ctrl+Alt+Shift+Win+0")]
    public void ToString_RoundTrips(string input, string expected)
    {
        Assert.True(HotkeyParser.TryParse(input, out var hotkey));
        Assert.Equal(expected, hotkey.ToString());
        Assert.True(HotkeyParser.TryParse(hotkey.ToString(), out var again));
        Assert.Equal(hotkey, again);
    }

    [Fact]
    public void FromKey_BuildsCanonicalText()
    {
        Assert.True(HotkeyParser.TryCreate(HotkeyModifiers.Alt | HotkeyModifiers.Control, 0x4B, out var hotkey));
        Assert.Equal("Ctrl+Alt+K", hotkey.ToString());
        Assert.False(HotkeyParser.TryCreate(HotkeyModifiers.None, 0x4B, out _));
        Assert.False(HotkeyParser.TryCreate(HotkeyModifiers.Control, 0x10, out _));
    }
}
