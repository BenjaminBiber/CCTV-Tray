using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Settings;

public class StreamSettingsValidationTests
{
    private static IReadOnlyList<string> Validate(StreamSettings stream) =>
        SettingsValidator.Validate(new AppSettings { Stream = stream });

    [Fact]
    public void Defaults_AreValid()
    {
        var stream = new StreamSettings();

        Assert.Empty(Validate(stream));
        Assert.Equal(StreamQuality.P720, stream.Quality);
        Assert.Equal(47110, stream.Port);
        Assert.Null(stream.VideoDevice);
        Assert.Null(stream.AudioDevice);
        Assert.Null(stream.Token);
        Assert.Null(stream.BindAddress);
    }

    [Theory]
    [InlineData(1024)]
    [InlineData(65535)]
    public void PortAtBounds_IsValid(int port)
    {
        Assert.Empty(Validate(new StreamSettings { Port = port }));
    }

    [Theory]
    [InlineData(1023)]
    [InlineData(65536)]
    [InlineData(0)]
    public void PortOutOfRange_IsError(int port)
    {
        Assert.Contains(Validate(new StreamSettings { Port = port }), e => e.Contains("stream.port"));
    }

    [Fact]
    public void UndefinedQuality_IsError()
    {
        Assert.Contains(Validate(new StreamSettings { Quality = (StreamQuality)7 }), e => e.Contains("Qualität"));
    }

    [Theory]
    [InlineData("kurz")]
    [InlineData("abcdefghijklmnopqrstu=")]
    [InlineData("abcdefghijklmnopqrst+/")]
    public void InvalidToken_IsError(string token)
    {
        Assert.Contains(Validate(new StreamSettings { Token = token }), e => e.Contains("Token"));
    }

    [Fact]
    public void Base64UrlToken_IsValid()
    {
        Assert.Empty(Validate(new StreamSettings { Token = "Ab-_0123456789abcdefgh" }));
    }

    [Theory]
    [InlineData("::1")]
    [InlineData("192.168.1")]
    [InlineData("rechner")]
    public void NonIpv4BindAddress_IsError(string address)
    {
        Assert.Contains(Validate(new StreamSettings { BindAddress = address }), e => e.Contains("Bind-Adresse"));
    }

    [Fact]
    public void Ipv4BindAddress_IsValid()
    {
        Assert.Empty(Validate(new StreamSettings { BindAddress = "10.0.0.5" }));
    }

    [Fact]
    public void BlankDeviceNames_AreErrors()
    {
        var errors = Validate(new StreamSettings { VideoDevice = " ", AudioDevice = "" });

        Assert.Contains(errors, e => e.Contains("Webcam"));
        Assert.Contains(errors, e => e.Contains("Mikrofon"));
    }

    [Fact]
    public void MissingSection_IsError()
    {
        Assert.Contains(SettingsValidator.Validate(new AppSettings { Stream = null! }), e => e.Contains("stream"));
    }
}
