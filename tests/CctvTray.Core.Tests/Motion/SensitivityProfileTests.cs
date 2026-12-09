using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public class SensitivityProfileTests
{
    [Fact]
    public void Anchors_MatchPlan()
    {
        Assert.Equal(new SensitivityProfile(40, 0.03), SensitivityProfile.For(1));
        Assert.Equal(new SensitivityProfile(25, 0.008), SensitivityProfile.For(5));
        Assert.Equal(new SensitivityProfile(12, 0.001, 3),SensitivityProfile.For(10));
    }

    [Fact]
    public void HigherSensitivity_LowersBothThresholdsMonotonically()
    {
        for (var s = 1; s < 10; s++)
        {
            var lower = SensitivityProfile.For(s);
            var higher = SensitivityProfile.For(s + 1);
            Assert.True(higher.PixelThreshold < lower.PixelThreshold, $"Δ bei {s + 1}");
            Assert.True(higher.MinAreaFraction < lower.MinAreaFraction, $"Fläche bei {s + 1}");
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(11, 10)]
    public void OutOfRange_IsClamped(int input, int expected)
    {
        Assert.Equal(SensitivityProfile.For(expected), SensitivityProfile.For(input));
    }
}
