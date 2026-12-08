using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

/// <summary>
/// Encoder-Ersatz: schreibt nach <see cref="SegmentDelay"/> eine Playlist mit einem Segment in den Ordner aus den
/// Argumenten oder beendet sich mit <see cref="ExitCode"/>, wenn <see cref="ExitInsteadOfSegment"/> gesetzt ist.
/// </summary>
internal sealed class FakeEncoder : IStreamEncoder
{
    private readonly TaskCompletionSource<int> _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public FakeEncoder(IReadOnlyList<string> arguments)
    {
        Arguments = arguments;
        Directory = Path.GetDirectoryName(arguments[^1])!;
    }

    public IReadOnlyList<string> Arguments { get; }

    public string Directory { get; }

    public TimeSpan SegmentDelay { get; init; } = TimeSpan.FromMilliseconds(50);

    public bool ExitInsteadOfSegment { get; init; }

    public bool NeverProduce { get; init; }

    public int ExitCode { get; init; } = 1;

    public int StopCalls { get; private set; }

    public bool Disposed { get; private set; }

    public Task<int> Exited => _exited.Task;

    public string? LastError { get; set; }

    public void Run()
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(SegmentDelay);
            if (ExitInsteadOfSegment)
            {
                Crash(ExitCode);
            }
            else if (!NeverProduce)
            {
                await File.WriteAllBytesAsync(Path.Combine(Directory, "seg_00000.ts"), [0x47, 0, 0, 0]);
                await File.WriteAllTextAsync(Path.Combine(Directory, "index.m3u8"), "#EXTM3U\n#EXTINF:2.0,\nseg_00000.ts\n");
            }
        });
    }

    public void Crash(int code) => _exited.TrySetResult(code);

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        StopCalls++;
        _exited.TrySetResult(0);
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}
