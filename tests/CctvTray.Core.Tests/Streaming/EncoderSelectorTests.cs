using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

public sealed class EncoderSelectorTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Streaming", "Fixtures", name));

    [Fact]
    public void Candidates_HavePlannedOrder()
    {
        Assert.Equal(["h264_nvenc", "h264_qsv", "h264_amf", "h264_mf", "libopenh264"], EncoderSelector.Candidates);
    }

    [Fact]
    public void Parse_ReadsOnlyEncoderLinesAfterSeparator()
    {
        var encoders = EncoderSelector.ParseEncoders(Fixture("encoders-all.txt"));

        Assert.Contains("h264_qsv", encoders);
        Assert.Contains("libopenh264", encoders);
        Assert.Contains("aac", encoders);
        Assert.DoesNotContain("=", encoders);
        Assert.DoesNotContain("Encoders:", encoders);
    }

    [Fact]
    public void Order_AllAvailable_FollowsCandidateOrder()
    {
        var ordered = EncoderSelector.Order(EncoderSelector.ParseEncoders(Fixture("encoders-all.txt")));

        Assert.Equal(["h264_nvenc", "h264_qsv", "h264_amf", "h264_mf", "libopenh264"], ordered);
    }

    [Fact]
    public void Order_SoftwareOnly_KeepsMfBeforeOpenH264()
    {
        var ordered = EncoderSelector.Order(EncoderSelector.ParseEncoders(Fixture("encoders-software.txt")));

        Assert.Equal(["h264_mf", "libopenh264"], ordered);
    }

    [Fact]
    public void Order_NoCandidate_IsEmpty()
    {
        Assert.Empty(EncoderSelector.Order(EncoderSelector.ParseEncoders(Fixture("encoders-none.txt"))));
    }

    [Fact]
    public async Task Select_SkipsCandidatesWhoseProbeFails()
    {
        var probed = new List<string>();
        var available = EncoderSelector.ParseEncoders(Fixture("encoders-all.txt"));

        // Wie auf einem Rechner mit Intel-Grafik: nvenc und amf melden sich, laufen aber nicht.
        var selected = await EncoderSelector.SelectAsync(available, (encoder, _) =>
        {
            probed.Add(encoder);
            return Task.FromResult(encoder != "h264_nvenc");
        }, TestContext.Current.CancellationToken);

        Assert.Equal("h264_qsv", selected);
        Assert.Equal(["h264_nvenc", "h264_qsv"], probed);
    }

    [Fact]
    public async Task Select_AllProbesFail_ReturnsNull()
    {
        var probed = new List<string>();
        var selected = await EncoderSelector.SelectAsync(
            EncoderSelector.ParseEncoders(Fixture("encoders-software.txt")),
            (encoder, _) =>
            {
                probed.Add(encoder);
                return Task.FromResult(false);
            },
            TestContext.Current.CancellationToken);

        Assert.Null(selected);
        Assert.Equal(["h264_mf", "libopenh264"], probed);
    }

    [Fact]
    public async Task Select_NoCandidateAvailable_ReturnsNullWithoutProbing()
    {
        var selected = await EncoderSelector.SelectAsync(
            EncoderSelector.ParseEncoders(Fixture("encoders-none.txt")),
            (_, _) => throw new InvalidOperationException("darf nicht prüfen"),
            TestContext.Current.CancellationToken);

        Assert.Null(selected);
    }
}
