using System.Text;
using System.Text.Json;
using CctvTray.Core.Bridge;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Bridge;

public class BridgeProtocolTests
{
    private static readonly Guid CameraId = Guid.Parse("6f1c2a52-0d7e-4c55-9a43-1f2b3c4d5e6f");

    [Fact]
    public void EmptyHostMessageHasTypeAndVersion()
    {
        Assert.Equal("""{"type":"streams.start","v":1}""", BridgeProtocol.Serialize(new StreamsStartMessage()));
        Assert.Equal("""{"type":"streams.stop","v":1}""", BridgeProtocol.Serialize(new StreamsStopMessage()));
        Assert.Equal("""{"type":"network.resume","v":1}""", BridgeProtocol.Serialize(new NetworkResumeMessage()));
        Assert.Equal("""{"type":"view.toggle","v":1}""", BridgeProtocol.Serialize(new ViewToggleMessage()));
    }

    [Fact]
    public void HostMessageFieldsAreFlatAndCamelCase()
    {
        Assert.Equal("""{"type":"visibility","v":1,"visible":true}""", BridgeProtocol.Serialize(new VisibilityMessage(true)));
        Assert.Equal("""{"type":"pin.state","v":1,"pinned":true}""", BridgeProtocol.Serialize(new PinStateMessage(true)));
        Assert.Equal("""{"type":"snapshot.saved","v":1,"channel":2,"fileName":"a.png"}""", BridgeProtocol.Serialize(new SnapshotSavedMessage(2, "a.png")));
        Assert.Equal("""{"type":"snapshot.failed","v":1,"channel":3,"reason":"disk"}""", BridgeProtocol.Serialize(new SnapshotFailedMessage(3, "disk")));
    }

    [Fact]
    public void MotionMessagesSerialize()
    {
        Assert.Equal(
            $$$"""{"type":"motion.state","v":1,"cameraId":"{{{CameraId}}}","active":true,"box":{"x":0.1,"y":0.2,"width":0.3,"height":0.4}}""",
            BridgeProtocol.Serialize(new MotionStateMessage(CameraId, true, new Core.Motion.MotionBox(0.1, 0.2, 0.3, 0.4))));
        Assert.Equal(
            $$"""{"type":"motion.state","v":1,"cameraId":"{{CameraId}}","active":false}""",
            BridgeProtocol.Serialize(new MotionStateMessage(CameraId, false, null)));
        Assert.Equal(
            $$"""{"type":"motion.view","v":1,"action":"select","cameraId":"{{CameraId}}"}""",
            BridgeProtocol.Serialize(new MotionViewMessage("select", CameraId)));
        Assert.Equal("""{"type":"motion.view","v":1,"action":"restore"}""", BridgeProtocol.Serialize(new MotionViewMessage("restore", null)));
    }

    [Fact]
    public void ParsesUserInteraction()
    {
        AssertParsed<UserInteractionMessage>("""{"v":1,"type":"user.interaction","kind":"key"}""", m => Assert.Equal("key", m.Kind));
        AssertParsed<UserInteractionMessage>("""{"v":1,"type":"user.interaction"}""", m => Assert.Null(m.Kind));
    }

    [Fact]
    public void ConfigMessageContainsCamerasAppearanceAndPlayback()
    {
        var message = new ConfigMessage(
            [new BridgeCamera(1, CameraId, "Hof", "https://example.com/a.m3u8")],
            new AppearanceSettings { ColorLook = ColorLook.PhosphorGreen },
            new PlaybackSettings());

        using var json = JsonDocument.Parse(BridgeProtocol.Serialize(message));
        var root = json.RootElement;

        Assert.Equal("config", root.GetProperty("type").GetString());
        Assert.Equal(1, root.GetProperty("v").GetInt32());
        var camera = root.GetProperty("cameras")[0];
        Assert.Equal(1, camera.GetProperty("channel").GetInt32());
        Assert.Equal(CameraId, camera.GetProperty("id").GetGuid());
        Assert.Equal("Hof", camera.GetProperty("name").GetString());
        Assert.Equal("https://example.com/a.m3u8", camera.GetProperty("streamUrl").GetString());
        Assert.Equal("phosphorGreen", root.GetProperty("appearance").GetProperty("colorLook").GetString());
        Assert.Equal(60, root.GetProperty("playback").GetProperty("graceSeconds").GetInt32());
    }

    [Fact]
    public void ParsesEveryWebMessageType()
    {
        AssertParsed<ReadyMessage>("""{"v":1,"type":"ready","hlsVersion":"1.6.2"}""", m => Assert.Equal("1.6.2", m.HlsVersion));
        AssertParsed<TileStateMessage>(
            $$"""{"v":1,"type":"tile.state","channel":2,"cameraId":"{{CameraId}}","state":"nosignal","reason":"http 404"}""",
            m =>
            {
                Assert.Equal(2, m.Channel);
                Assert.Equal(CameraId, m.CameraId);
                Assert.Equal("nosignal", m.State);
                Assert.Equal("http 404", m.Reason);
            });
        AssertParsed<SnapshotMessage>(
            $$"""{"v":1,"type":"snapshot","channel":1,"cameraId":"{{CameraId}}","pngBase64":"iVBO","width":1920,"height":1080}""",
            m => Assert.Equal((1920, 1080, "iVBO"), (m.Width, m.Height, m.PngBase64)));
        AssertParsed<PinToggleMessage>("""{"v":1,"type":"pin.toggle"}""", _ => { });
        AssertParsed<SettingsOpenMessage>("""{"v":1,"type":"settings.open"}""", _ => { });
        AssertParsed<CamerasManageMessage>("""{"v":1,"type":"cameras.manage"}""", _ => { });
        AssertParsed<FlyoutCloseMessage>("""{"v":1,"type":"flyout.close"}""", _ => { });
        AssertParsed<LogMessage>("""{"v":1,"type":"log","level":"warn","message":"x","stack":"at y"}""",
            m => Assert.Equal(("warn", "x", "at y"), (m.Level, m.Message, m.Stack)));
    }

    [Fact]
    public void TypeMayFollowOtherProperties()
    {
        var result = BridgeProtocol.Parse("""{"level":"info","message":"m","v":1,"type":"log"}""");

        Assert.Equal(BridgeParseStatus.Ok, result.Status);
        Assert.IsType<LogMessage>(result.Message);
    }

    [Fact]
    public void ExtraPropertiesAreIgnored()
    {
        var result = BridgeProtocol.Parse("""{"v":1,"type":"pin.toggle","extra":42}""");

        Assert.Equal(BridgeParseStatus.Ok, result.Status);
    }

    [Fact]
    public void UnknownTypeIsReportedWithoutException()
    {
        var result = BridgeProtocol.Parse("""{"v":1,"type":"does.not.exist","x":1}""");

        Assert.Equal(BridgeParseStatus.UnknownType, result.Status);
        Assert.Equal("does.not.exist", result.Type);
        Assert.Null(result.Message);
    }

    [Fact]
    public void HostMessageTypeSentByWebIsUnknown()
    {
        Assert.Equal(BridgeParseStatus.UnknownType, BridgeProtocol.Parse("""{"v":1,"type":"config"}""").Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("\"ready\"")]
    [InlineData("[1,2]")]
    [InlineData("""{"v":1}""")]
    [InlineData("""{"v":1,"type":5}""")]
    [InlineData("""{"type":"ready"}""")]
    [InlineData("""{"v":2,"type":"ready"}""")]
    [InlineData("""{"v":"1","type":"ready"}""")]
    [InlineData("""{"v":1,"type":"tile.state","channel":"eins","cameraId":"x","state":"live"}""")]
    public void InvalidMessagesAreReportedWithoutException(string? json)
    {
        var result = BridgeProtocol.Parse(json);

        Assert.Equal(BridgeParseStatus.Invalid, result.Status);
        Assert.Null(result.Message);
        Assert.False(string.IsNullOrEmpty(result.Error));
    }

    [Fact]
    public void ShortTextIsNotTruncated()
    {
        Assert.Equal("kurz", BridgeProtocol.TruncateUtf8("kurz"));
    }

    [Fact]
    public void LongTextIsTruncatedToFourKilobytes()
    {
        var text = new string('a', 10_000);

        var truncated = BridgeProtocol.TruncateUtf8(text);

        Assert.True(Encoding.UTF8.GetByteCount(truncated) <= BridgeProtocol.MaxLogBytes);
        Assert.EndsWith("…", truncated);
        Assert.StartsWith("aaaa", truncated);
    }

    [Fact]
    public void TruncationDoesNotSplitCharacters()
    {
        var text = string.Concat(Enumerable.Repeat("ä😀", 2000));

        var truncated = BridgeProtocol.TruncateUtf8(text, 100);

        Assert.True(Encoding.UTF8.GetByteCount(truncated) <= 100);
        Assert.DoesNotContain('�', Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(truncated)));
        Assert.False(char.IsHighSurrogate(truncated[^2]));
    }

    private static void AssertParsed<T>(string json, Action<T> check) where T : WebMessage
    {
        var result = BridgeProtocol.Parse(json);

        Assert.Equal(BridgeParseStatus.Ok, result.Status);
        var message = Assert.IsType<T>(result.Message);
        Assert.Equal(1, message.V);
        check(message);
    }
}
