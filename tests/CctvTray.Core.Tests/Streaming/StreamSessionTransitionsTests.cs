using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

public sealed class StreamSessionTransitionsTests
{
    private static readonly (StreamSessionState From, StreamSessionState To)[] Allowed =
    [
        (StreamSessionState.Stopped, StreamSessionState.Starting),
        (StreamSessionState.Starting, StreamSessionState.Live),
        (StreamSessionState.Starting, StreamSessionState.Failed),
        (StreamSessionState.Starting, StreamSessionState.Stopping),
        (StreamSessionState.Live, StreamSessionState.Stopping),
        (StreamSessionState.Live, StreamSessionState.Failed),
        (StreamSessionState.Stopping, StreamSessionState.Stopped),
        (StreamSessionState.Failed, StreamSessionState.Stopped),
    ];

    public static TheoryData<StreamSessionState, StreamSessionState> AllowedData()
    {
        var data = new TheoryData<StreamSessionState, StreamSessionState>();
        foreach (var (from, to) in Allowed)
        {
            data.Add(from, to);
        }

        return data;
    }

    public static TheoryData<StreamSessionState, StreamSessionState> ForbiddenData()
    {
        var data = new TheoryData<StreamSessionState, StreamSessionState>();
        foreach (var from in Enum.GetValues<StreamSessionState>())
        {
            foreach (var to in Enum.GetValues<StreamSessionState>())
            {
                if (!Allowed.Contains((from, to)))
                {
                    data.Add(from, to);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllowedData))]
    public void Allowed_Transitions(StreamSessionState from, StreamSessionState to)
    {
        Assert.True(StreamSessionTransitions.IsAllowed(from, to));
    }

    [Theory]
    [MemberData(nameof(ForbiddenData))]
    public void Forbidden_Transitions(StreamSessionState from, StreamSessionState to)
    {
        Assert.False(StreamSessionTransitions.IsAllowed(from, to));
    }

    [Fact]
    public void ForbiddenData_CoversAllRemainingPairs()
    {
        Assert.Equal(5 * 5 - Allowed.Length, ForbiddenData().Count);
    }
}
