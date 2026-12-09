using CctvTray.Core.Motion;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Motion;

public class MotionDetectorTests
{
    private const int WarmUpFrames = 6; // 3 s bei 2 fps

    private static List<MotionFrameResult> Run(MotionDetector detector, IEnumerable<byte[]> frames)
    {
        var results = new List<MotionFrameResult>();
        var i = 0;
        foreach (var frame in frames)
        {
            results.Add(detector.Process(frame, FrameFactory.At(i++)));
        }

        return results;
    }

    private static int Count(List<MotionFrameResult> results, MotionTransition transition) =>
        results.Count(r => r.Transition == transition);

    [Fact]
    public void StillNoise_ReportsNothing()
    {
        var factory = new FrameFactory();
        var results = Run(new MotionDetector(5), Enumerable.Range(0, 120).Select(_ => factory.Frame()));

        Assert.Equal(0, Count(results, MotionTransition.MotionStarted));
    }

    [Theory]
    [InlineData(32, 18)] // 576 px = 1 %
    [InlineData(48, 36)] // 1728 px = 3 %
    public void MovingRectangle_StartsOnSecondFrameAboveThreshold(int w, int h)
    {
        var factory = new FrameFactory();
        var frames = Enumerable.Range(0, 20).Select(i =>
            i < WarmUpFrames ? factory.Frame() : factory.Frame(rect: (20 + ((i - WarmUpFrames) * 8), 60, w, h)));
        var detector = new MotionDetector(5);

        var results = Run(detector, frames);

        var firstAbove = results.FindIndex(r => !r.WarmingUp && r.Fraction >= detector.Profile.MinAreaFraction);
        Assert.Equal(WarmUpFrames, firstAbove);
        Assert.Equal(firstAbove + 1, results.FindIndex(r => r.Transition == MotionTransition.MotionStarted));
        Assert.Equal(1, Count(results, MotionTransition.MotionStarted));
        Assert.True(results[^1].Active);
        Assert.NotNull(results[^1].Box);
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(5, 0)]
    public void TinyObject_DetectedOnlyAtHighSensitivity(int sensitivity, int expectedStarts)
    {
        // 10×6 = 60 px ≈ 0,1 % von 320×180
        var factory = new FrameFactory();
        var frames = Enumerable.Range(0, 30).Select(i =>
            i < WarmUpFrames ? factory.Frame() : factory.Frame(rect: (100 + ((i - WarmUpFrames) * 4), 120, 10, 6)));

        var results = Run(new MotionDetector(sensitivity), frames);

        Assert.Equal(expectedStarts, Count(results, MotionTransition.MotionStarted));
        if (expectedStarts > 0)
        {
            var box = results[^1].Box!.Value;
            Assert.InRange(box.Width * MotionDetector.FrameWidth, 10, 14);
            Assert.InRange(box.Height * MotionDetector.FrameHeight, 6, 10);
        }
    }

    [Fact]
    public void ScatteredSinglePixels_TwoPercent_ReportNothingAtHighSensitivity()
    {
        var factory = new FrameFactory();
        var rain = new Random(7);
        var drops = MotionDetector.FrameSize / 50; // 2 %
        var frames = Enumerable.Range(0, 60).Select(i =>
        {
            var frame = factory.Frame();
            if (i >= WarmUpFrames)
            {
                for (var d = 0; d < drops; d++)
                {
                    frame[rain.Next(MotionDetector.FrameSize)] = 180; // Δ 60 zum Grund
                }
            }

            return frame;
        });

        var results = Run(new MotionDetector(10), frames);

        Assert.Contains(results, r => !r.WarmingUp && r.Box is not null); // Rauschen ist als Änderung sichtbar
        Assert.Equal(0, Count(results, MotionTransition.MotionStarted));
    }

    [Fact]
    public void MovementOnlyInIgnoreZone_ReportsNothing()
    {
        var factory = new FrameFactory();
        var mask = new ZoneMask([new IgnoreZone { X = 0, Y = 0, Width = 0.3, Height = 0.3 }]);
        var frames = Enumerable.Range(0, 40).Select(i =>
            i < WarmUpFrames ? factory.Frame() : factory.Frame(rect: (4 + (i % 8 * 6), 8, 32, 18)));

        var results = Run(new MotionDetector(5, mask), frames);

        Assert.Equal(0, Count(results, MotionTransition.MotionStarted));
    }

    [Fact]
    public void Configure_AppliesZoneWithoutReset()
    {
        var factory = new FrameFactory();
        var detector = new MotionDetector(5);
        var results = new List<MotionFrameResult>();
        for (var i = 0; i < 60; i++)
        {
            if (i == 20)
            {
                detector.Configure(7, new ZoneMask([new IgnoreZone { X = 0, Y = 0, Width = 0.3, Height = 0.3 }]));
            }

            var frame = i < WarmUpFrames ? factory.Frame() : factory.Frame(rect: (4 + (i % 8 * 6), 8, 32, 18));
            results.Add(detector.Process(frame, FrameFactory.At(i)));
        }

        Assert.Equal(1, Count(results.Take(20).ToList(), MotionTransition.MotionStarted));
        Assert.Equal(SensitivityProfile.For(7), detector.Profile);
        Assert.False(results[20].WarmingUp);
        Assert.Equal(0, Count(results.Skip(20).ToList(), MotionTransition.MotionStarted));
        Assert.Equal(1, Count(results.Skip(20).ToList(), MotionTransition.MotionEnded));
    }

    [Fact]
    public void BrightnessJump_ResetsModelWithoutReport()
    {
        var factory = new FrameFactory();
        var frames = Enumerable.Range(0, 30).Select(i => factory.Frame(level: i < 10 ? 100 : 190));

        var results = Run(new MotionDetector(5), frames);

        Assert.Equal(0, Count(results, MotionTransition.MotionStarted));
        Assert.True(results[10].LightChange);
        Assert.True(results[10].WarmingUp);
        Assert.All(results.Skip(11).Take(WarmUpFrames - 1), r => Assert.True(r.WarmingUp));
        Assert.All(results.Skip(10 + WarmUpFrames), r => Assert.True(r.Fraction < 0.01));
    }

    [Fact]
    public void MotionEnded_TenFramesAfterLastFrameAboveThreshold()
    {
        var factory = new FrameFactory();
        var frames = Enumerable.Range(0, 40).Select(i =>
            i is >= WarmUpFrames and < 10 ? factory.Frame(rect: (20 + (i * 8), 60, 48, 36)) : factory.Frame());
        var detector = new MotionDetector(5);

        var results = Run(detector, frames);

        var lastAbove = results.FindLastIndex(r => !r.WarmingUp && r.Fraction >= detector.Profile.MinAreaFraction);
        Assert.Equal(9, lastAbove);
        Assert.Equal(lastAbove + 10, results.FindIndex(r => r.Transition == MotionTransition.MotionEnded));
        Assert.True(results[lastAbove + 9].Active);
        Assert.False(results[lastAbove + 10].Active);
        Assert.Equal(1, Count(results, MotionTransition.MotionEnded));
    }

    [Fact]
    public void WarmUp_NoReportDuringFirstThreeSeconds()
    {
        var factory = new FrameFactory();
        var frames = Enumerable.Range(0, 12).Select(i => factory.Frame(rect: (20 + (i * 8), 60, 48, 36)));

        var results = Run(new MotionDetector(5), frames);

        Assert.All(results.Take(WarmUpFrames), r =>
        {
            Assert.True(r.WarmingUp);
            Assert.Equal(MotionTransition.None, r.Transition);
        });
        Assert.Equal(WarmUpFrames + 1, results.FindIndex(r => r.Transition == MotionTransition.MotionStarted));
    }

    [Fact]
    public void Reset_StartsNewWarmUp()
    {
        var factory = new FrameFactory();
        var detector = new MotionDetector(5);
        Run(detector, Enumerable.Range(0, 10).Select(_ => factory.Frame()));

        detector.Reset();
        var result = detector.Process(factory.Frame(), FrameFactory.At(10));

        Assert.True(result.WarmingUp);
        Assert.True(detector.Process(factory.Frame(), FrameFactory.At(15)).WarmingUp);
        Assert.False(detector.Process(factory.Frame(), FrameFactory.At(16)).WarmingUp);
    }

    [Fact]
    public void WrongFrameSize_Throws()
    {
        Assert.Throws<ArgumentException>(() => new MotionDetector(5).Process(new byte[10], TimeSpan.Zero));
    }
}
