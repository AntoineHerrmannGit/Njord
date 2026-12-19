using Njord.Domain.Time;

namespace Njord.Business.Tests.Time;

/// <summary>Replay drives time from the events, to the nanosecond, so a backtest gives the same result on every run.</summary>
public sealed class ReplayTimeTests
{
    private static readonly Timestamp _sessionOpen = Timestamp.FromDateTime(new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Utc));

    [Fact]
    public void Strategy_sees_the_time_of_the_replayed_event_to_the_nanosecond()
    {
        // Given a replay starting at the session open
        var clock = new ReplayClock(_sessionOpen);
        var tickTime = _sessionOpen + new TimeSpanNs(123);

        // When a tick stamped 09:30:00.000000123 is replayed
        clock.TryAdvanceTo(tickTime);

        // Then the time seen by the strategy is exactly the tick time
        Assert.Equal("2026-12-21T09:30:00.000000123Z", clock.Now.ToString());
    }

    [Fact]
    public void Time_stands_still_between_replayed_events()
    {
        // Given a replay positioned on a tick
        var clock = new ReplayClock(_sessionOpen);
        clock.TryAdvanceTo(_sessionOpen + TimeSpanNs.FromMilliseconds(5));

        // When the strategy reads the time several times while handling it
        var first = clock.Now;
        var second = clock.Now;

        // Then it always gets the tick time, whatever the processing time
        Assert.Equal(first, second);
        Assert.Equal(_sessionOpen + TimeSpanNs.FromMilliseconds(5), second);
    }

    [Fact]
    public void Out_of_order_event_does_not_move_time_back()
    {
        // Given a replay that reached 09:30:01
        var clock = new ReplayClock(_sessionOpen);
        clock.TryAdvanceTo(_sessionOpen + TimeSpanNs.FromSeconds(1));

        // When an event stamped 09:30:00.5 arrives late
        var accepted = clock.TryAdvanceTo(_sessionOpen + TimeSpanNs.FromMilliseconds(500));

        // Then it is reported to the caller and time stays at 09:30:01
        Assert.False(accepted);
        Assert.Equal(_sessionOpen + TimeSpanNs.FromSeconds(1), clock.Now);
    }
}
