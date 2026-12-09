using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public class MotionBackoffTests
{
    [Fact]
    public void Next_DoublesUpToMaximum_ResetStartsOver()
    {
        var backoff = new MotionBackoff();

        var delays = Enumerable.Range(0, 8).Select(_ => backoff.Next().TotalSeconds).ToArray();
        backoff.Reset();

        Assert.Equal([1, 2, 4, 8, 16, 30, 30, 30], delays);
        Assert.Equal(MotionBackoff.Initial, backoff.Next());
    }
}
