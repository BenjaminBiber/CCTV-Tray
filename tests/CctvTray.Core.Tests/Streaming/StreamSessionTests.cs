using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using CctvTray.Core.Settings;
using CctvTray.Core.Streaming;
using Microsoft.Extensions.Logging;

namespace CctvTray.Core.Tests.Streaming;

public sealed class StreamSessionTests : IAsyncDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cctv-session-" + Guid.NewGuid().ToString("N"));
    private readonly string _token = StreamToken.Create();
    private readonly CapturingLoggerFactory _logs = new();
    private readonly List<FakeEncoder> _encoders = [];
    private readonly List<StreamStateChangedEventArgs> _changes = [];
    private readonly HttpClient _http = new();
    private Func<IReadOnlyList<string>, FakeEncoder> _create = args => new FakeEncoder(args);
    private StreamSession? _session;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        if (_session is not null)
        {
            await _session.DisposeAsync();
        }

        _http.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private StreamSession Session(TimeSpan? startTimeout = null)
    {
        _session = new StreamSession(
            args =>
            {
                var encoder = _create(args);
                _encoders.Add(encoder);
                encoder.Run();
                return encoder;
            },
            TimeProvider.System,
            _logs)
        {
            StartTimeout = startTimeout ?? TimeSpan.FromSeconds(5),
        };
        _session.StateChanged += (_, e) =>
        {
            lock (_changes)
            {
                _changes.Add(e);
            }
        };
        return _session;
    }

    private StreamSessionRequest Request(bool testSource = false) =>
        new("h264_mf", StreamQuality.P720, _token, 0, [IPAddress.Loopback], _root)
        {
            VideoDevice = "HD Web Camera",
            TestSource = testSource,
        };

    private List<StreamSessionState> States()
    {
        lock (_changes)
        {
            return _changes.Select(c => c.Current).ToList();
        }
    }

    private static bool PortOpen(int port)
    {
        using var client = new TcpClient();
        try
        {
            client.Connect(IPAddress.Loopback, port);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(watch.Elapsed < timeout, "Bedingung nicht erreicht");
            await Task.Delay(20, Ct);
        }
    }

    [Fact]
    public async Task Start_ServesPlaylistAndGoesLive()
    {
        var session = Session();

        Assert.True(await session.StartAsync(Request(), Ct));

        Assert.Equal(StreamSessionState.Live, session.State);
        Assert.Equal([StreamSessionState.Starting, StreamSessionState.Live], States());
        Assert.StartsWith(_root, session.Directory);
        using var response = await _http.GetAsync($"http://127.0.0.1:{session.Port}/live/{_token}/index.m3u8", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("seg_00000.ts", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Stop_ReleasesEncoderPortAndDirectory()
    {
        var session = Session();
        await session.StartAsync(Request(), Ct);
        var port = session.Port;
        var directory = session.Directory!;

        await session.StopAsync("Senden stoppen", Ct);

        Assert.Equal(StreamSessionState.Stopped, session.State);
        Assert.Equal(
            [StreamSessionState.Starting, StreamSessionState.Live, StreamSessionState.Stopping, StreamSessionState.Stopped],
            States());
        Assert.Equal(1, _encoders[0].StopCalls);
        Assert.True(_encoders[0].Disposed);
        Assert.False(PortOpen(port));
        Assert.False(Directory.Exists(directory));
        Assert.Equal(0, session.Port);
        Assert.Null(session.Directory);
    }

    [Theory]
    [InlineData("Standby")]
    [InlineData("App-Ende")]
    public async Task Stop_LogsReason(string reason)
    {
        var session = Session();
        await session.StartAsync(Request(), Ct);

        await session.StopAsync(reason, Ct);

        Assert.Contains(_logs.Messages, m => m == $"Sendung: Live → Stopping ({reason})");
        Assert.Contains(_logs.Messages, m => m == $"Sendung: Stopping → Stopped ({reason})");
        lock (_changes)
        {
            Assert.Equal(reason, _changes.Single(c => c.Current == StreamSessionState.Stopping).Reason);
        }
    }

    [Fact]
    public async Task EncoderExitWhileLive_FailsLogsAndClosesPort()
    {
        var session = Session();
        await session.StartAsync(Request(), Ct);
        var port = session.Port;
        var directory = session.Directory!;
        _encoders[0].LastError = "Could not read frame";

        _encoders[0].Crash(-22);
        await WaitUntilAsync(() => session.State == StreamSessionState.Stopped, TimeSpan.FromSeconds(5));

        Assert.Equal(
            [StreamSessionState.Starting, StreamSessionState.Live, StreamSessionState.Failed, StreamSessionState.Stopped],
            States());
        Assert.Equal("ffmpeg unerwartet beendet (Code -22): Could not read frame", session.LastError);
        Assert.Contains(_logs.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("ffmpeg unerwartet beendet", StringComparison.Ordinal));
        Assert.False(PortOpen(port));
        Assert.False(Directory.Exists(directory));
        Assert.Equal(0, _encoders[0].StopCalls);
    }

    [Fact]
    public async Task DeviceRejectsFormat_RetriesWithoutVideoSizeAndFramerate()
    {
        var attempt = 0;
        _create = args => new FakeEncoder(args) { ExitInsteadOfSegment = attempt++ == 0 };
        var session = Session();

        Assert.True(await session.StartAsync(Request(), Ct));

        Assert.Equal(2, _encoders.Count);
        Assert.Contains("-video_size", _encoders[0].Arguments);
        Assert.DoesNotContain("-video_size", _encoders[1].Arguments);
        Assert.DoesNotContain("-framerate", _encoders[1].Arguments);
        Assert.Contains(_logs.Messages, m => m.Contains("zweiter Versuch ohne -video_size/-framerate", StringComparison.Ordinal));
        Assert.Equal(StreamSessionState.Live, session.State);
    }

    [Fact]
    public async Task BothAttemptsFail_EndsInStoppedWithError()
    {
        _create = args => new FakeEncoder(args) { ExitInsteadOfSegment = true, ExitCode = 5 };
        var session = Session();

        Assert.False(await session.StartAsync(Request(), Ct));

        Assert.Equal(2, _encoders.Count);
        Assert.Equal([StreamSessionState.Starting, StreamSessionState.Failed, StreamSessionState.Stopped], States());
        Assert.StartsWith("ffmpeg beendet mit Code 5", session.LastError);
        Assert.Empty(Directory.EnumerateDirectories(_root));
    }

    [Fact]
    public async Task TestSourceExit_DoesNotRetry()
    {
        _create = args => new FakeEncoder(args) { ExitInsteadOfSegment = true };
        var session = Session();

        Assert.False(await session.StartAsync(Request(testSource: true), Ct));

        Assert.Single(_encoders);
    }

    [Fact]
    public async Task NoSegmentInTime_FailsWithoutRetry()
    {
        _create = args => new FakeEncoder(args) { NeverProduce = true };
        var session = Session(TimeSpan.FromMilliseconds(300));

        Assert.False(await session.StartAsync(Request(), Ct));

        Assert.Single(_encoders);
        Assert.Equal(1, _encoders[0].StopCalls);
        Assert.Equal("Kein Segment nach 0.3 s", session.LastError?.Replace(',', '.'));
        Assert.Equal(StreamSessionState.Stopped, session.State);
    }

    [Fact]
    public async Task StopWhileStarting_EndsQuickly()
    {
        _create = args => new FakeEncoder(args) { NeverProduce = true };
        var session = Session(TimeSpan.FromSeconds(30));
        var start = session.StartAsync(Request(), Ct);
        await WaitUntilAsync(() => _encoders.Count == 1, TimeSpan.FromSeconds(5));

        var watch = Stopwatch.StartNew();
        await session.StopAsync("App-Ende", Ct);

        Assert.False(await start);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"Stopp dauerte {watch.Elapsed}");
        Assert.Equal([StreamSessionState.Starting, StreamSessionState.Stopping, StreamSessionState.Stopped], States());
        Assert.Equal(1, _encoders[0].StopCalls);
        Assert.Empty(Directory.EnumerateDirectories(_root));
    }

    [Fact]
    public async Task StartWhileLive_IsIgnored()
    {
        var session = Session();
        await session.StartAsync(Request(), Ct);

        Assert.False(await session.StartAsync(Request(), Ct));

        Assert.Single(_encoders);
        Assert.Equal(StreamSessionState.Live, session.State);
    }

    [Fact]
    public async Task StopWhenStopped_DoesNothing()
    {
        var session = Session();

        await session.StopAsync("Standby", Ct);

        Assert.Empty(States());
    }

    [Fact]
    public async Task EncoderStartThrows_FailsAndCleansUp()
    {
        _create = _ => throw new InvalidOperationException("ffmpeg fehlt");
        var session = Session();

        Assert.False(await session.StartAsync(Request(), Ct));

        Assert.Equal("Start fehlgeschlagen: ffmpeg fehlt", session.LastError);
        Assert.Equal(StreamSessionState.Stopped, session.State);
        Assert.Empty(Directory.EnumerateDirectories(_root));
    }

    [Fact]
    public async Task PortInUse_Fails()
    {
        using var blocker = new TcpListener(IPAddress.Loopback, 0);
        blocker.Start();
        var port = ((IPEndPoint)blocker.LocalEndpoint).Port;
        var session = Session();

        Assert.False(await session.StartAsync(Request() with { Port = port }, Ct));

        Assert.StartsWith("Start fehlgeschlagen", session.LastError);
        Assert.Empty(_encoders);
        Assert.Equal(StreamSessionState.Stopped, session.State);
    }

    [Fact]
    public async Task RestartAfterStop_Works()
    {
        var session = Session();
        await session.StartAsync(Request(), Ct);
        await session.StopAsync("Senden stoppen", Ct);

        Assert.True(await session.StartAsync(Request(), Ct));

        Assert.Equal(2, _encoders.Count);
    }

    [Fact]
    public void DeleteStaleDirectories_RemovesLeftovers()
    {
        Directory.CreateDirectory(Path.Combine(_root, "alt1"));
        Directory.CreateDirectory(Path.Combine(_root, "alt2"));
        File.WriteAllText(Path.Combine(_root, "alt2", "seg_00001.ts"), "x");

        Assert.Equal(2, StreamSession.DeleteStaleDirectories(_root));

        Assert.Empty(Directory.EnumerateDirectories(_root));
        Assert.Equal(0, StreamSession.DeleteStaleDirectories(Path.Combine(_root, "fehlt")));
    }

    [Fact]
    public async Task DeleteStaleDirectories_KeepsDirectoryOfRunningSession()
    {
        var session = Session();
        Assert.True(await session.StartAsync(Request(), Ct));
        var active = session.Directory!;
        File.WriteAllText(Path.Combine(active, "index.m3u8"), "#EXTM3U");
        Directory.CreateDirectory(Path.Combine(_root, "alt"));

        Assert.Equal(1, StreamSession.DeleteStaleDirectories(_root));

        Assert.True(File.Exists(Path.Combine(active, "index.m3u8")));
        await session.StopAsync("Senden stoppen", Ct);
        Assert.False(Directory.Exists(active));
    }
}
