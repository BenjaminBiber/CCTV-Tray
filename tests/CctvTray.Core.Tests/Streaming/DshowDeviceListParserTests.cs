using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

public class DshowDeviceListParserTests
{
    // Echte Ausgabe des Entwicklungsrechners (ffmpeg n9.1, BtbN lgpl-shared).
    private const string RealMachine = """
        [in#0 @ 000002895faae1c0] "HD Web Camera" (video)
        [in#0 @ 000002895faae1c0]   Alternative name "@device_pnp_\\?\usb#vid_05a3&pid_9331&mi_00#6&7c239da&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global"
        [in#0 @ 000002895faae1c0] "Mikrofon (HD Web Camera)" (audio)
        [in#0 @ 000002895faae1c0]   Alternative name "@device_cm_{33D9A762-90C8-11D0-BD43-00A0C911CE86}\wave_{31C3010C-0F6E-4348-8C8F-6B42A192B75B}"
        [in#0 @ 000002895faae1c0] "Mikrofon (Jabra BIZ 2400 II)" (audio)
        [in#0 @ 000002895faae1c0]   Alternative name "@device_cm_{33D9A762-90C8-11D0-BD43-00A0C911CE86}\wave_{16AEB1F3-A568-4106-AF35-BDA6678876F4}"
        Error opening input file dummy.
        """;

    [Fact]
    public void NoDevices_ReturnsEmpty()
    {
        const string output = """
            [in#0 @ 0000019c] Could not enumerate video devices (or none found).
            [in#0 @ 0000019c] Could not enumerate audio only devices (or none found).
            Error opening input file dummy.
            """;

        Assert.Empty(DshowDeviceListParser.Parse(output));
        Assert.Empty(DshowDeviceListParser.Parse(""));
        Assert.Empty(DshowDeviceListParser.Parse(null));
    }

    [Fact]
    public void OneWebcam_IsVideo()
    {
        const string output = "[in#0 @ 0001] \"Integrated Camera\" (video)\r\n[in#0 @ 0001]   Alternative name \"@device_pnp_x\"\r\nError opening input file dummy.\r\n";

        var device = Assert.Single(DshowDeviceListParser.Parse(output));

        Assert.Equal(new CaptureDevice("Integrated Camera", CaptureDeviceKind.Video, "@device_pnp_x"), device);
    }

    [Fact]
    public void WebcamAndMicrophones_FromRealMachine()
    {
        var devices = DshowDeviceListParser.Parse(RealMachine);

        Assert.Equal(3, devices.Count);
        Assert.Equal(new CaptureDevice("HD Web Camera", CaptureDeviceKind.Video,
            @"@device_pnp_\\?\usb#vid_05a3&pid_9331&mi_00#6&7c239da&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global"), devices[0]);
        Assert.Equal("Mikrofon (HD Web Camera)", devices[1].Name);
        Assert.Equal(CaptureDeviceKind.Audio, devices[1].Kind);
        Assert.Equal("Mikrofon (Jabra BIZ 2400 II)", devices[2].Name);
        Assert.Equal(CaptureDeviceKind.Audio, devices[2].Kind);
    }

    [Fact]
    public void UmlautsAndParenthesesInName_AreKept()
    {
        const string output = """
            [in#0 @ 01] "Kamera für Büro (Logitech C920) [2]" (video)
            [in#0 @ 01] "Mikrofonarray (Realtek(R) Audio)" (audio)
            """;

        var devices = DshowDeviceListParser.Parse(output);

        Assert.Equal("Kamera für Büro (Logitech C920) [2]", devices[0].Name);
        Assert.Equal("Mikrofonarray (Realtek(R) Audio)", devices[1].Name);
        Assert.Equal(CaptureDeviceKind.Audio, devices[1].Kind);
    }

    [Fact]
    public void AlternativeName_BelongsToPrecedingDevice()
    {
        const string output = """
            [in#0 @ 01] "Cam A" (video)
            [in#0 @ 01]   Alternative name "@alt_a"
            [in#0 @ 01] "Cam B" (video)
            [in#0 @ 01]   Alternative name "@alt_b"
            """;

        var devices = DshowDeviceListParser.Parse(output);

        Assert.Equal("@alt_a", devices[0].AlternativeName);
        Assert.Equal("@alt_b", devices[1].AlternativeName);
        Assert.DoesNotContain(devices, d => d.Name.StartsWith('@'));
    }

    [Fact]
    public void AudioOnly_HasNoVideo()
    {
        const string output = """
            [in#0 @ 01] Could not enumerate video devices (or none found).
            [in#0 @ 01] "Mikrofon (USB Audio Device)" (audio)
            [in#0 @ 01]   Alternative name "@device_cm_{x}\wave_{y}"
            """;

        var device = Assert.Single(DshowDeviceListParser.Parse(output));

        Assert.Equal(CaptureDeviceKind.Audio, device.Kind);
    }

    [Fact]
    public void LegacySectionHeaders_SetKind()
    {
        const string output = """
            [dshow @ 01] DirectShow video devices (some may be both video and audio devices)
            [dshow @ 01]  "Old Cam"
            [dshow @ 01]     Alternative name "@old"
            [dshow @ 01] DirectShow audio devices
            [dshow @ 01]  "Old Mic"
            """;

        var devices = DshowDeviceListParser.Parse(output);

        Assert.Equal(new CaptureDevice("Old Cam", CaptureDeviceKind.Video, "@old"), devices[0]);
        Assert.Equal(new CaptureDevice("Old Mic", CaptureDeviceKind.Audio), devices[1]);
    }
}
