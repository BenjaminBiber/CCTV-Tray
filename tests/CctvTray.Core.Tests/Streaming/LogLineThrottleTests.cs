using CctvTray.Core.Streaming;
using Microsoft.Extensions.Time.Testing;

namespace CctvTray.Core.Tests.Streaming;

public sealed class LogLineThrottleTests
{
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void PassesUpToLimitThenSuppresses()
    {
        var throttle = new LogLineThrottle(_time, maxLines: 2, window: TimeSpan.FromSeconds(10));

        Assert.Equal("a", throttle.Next("a"));
        Assert.Equal("b", throttle.Next("b"));
        Assert.Null(throttle.Next("c"));
        Assert.Null(throttle.Next("d"));
    }

    [Fact]
    public void NewWindow_ReportsSuppressedCount()
    {
        var throttle = new LogLineThrottle(_time, maxLines: 1, window: TimeSpan.FromSeconds(10));
        throttle.Next("a");
        throttle.Next("b");
        throttle.Next("c");

        _time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal("(2 Zeilen unterdrückt) d", throttle.Next("d"));
        Assert.Null(throttle.Next("e"));
    }

    [Fact]
    public void LongLines_AreShortened()
    {
        var throttle = new LogLineThrottle(_time, maxLength: 10);

        Assert.Equal("012345678…", throttle.Next(new string('0', 1) + "123456789abcdef"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyLines_AreIgnored(string? line)
    {
        var throttle = new LogLineThrottle(_time, maxLines: 1);

        Assert.Null(throttle.Next(line));
        Assert.Equal("x", throttle.Next("x"));
    }
}
