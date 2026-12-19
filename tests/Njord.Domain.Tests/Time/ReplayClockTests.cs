using Njord.Domain.Time;

namespace Njord.Domain.Tests.Time;

public sealed class ReplayClockTests
{
    private static readonly Timestamp _start = new(1_000);

    [Fact]
    public void New_clock_shows_its_start_time()
    {
        var clock = new ReplayClock(_start);

        Assert.Equal(_start, clock.Now);
    }

    [Fact]
    public void Advancing_moves_the_clock_to_the_given_time()
    {
        var clock = new ReplayClock(_start);

        var advanced = clock.TryAdvanceTo(new Timestamp(2_000));

        Assert.True(advanced);
        Assert.Equal(new Timestamp(2_000), clock.Now);
    }

    [Fact]
    public void Advancing_to_the_current_time_is_accepted()
    {
        var clock = new ReplayClock(_start);

        Assert.True(clock.TryAdvanceTo(_start));
        Assert.Equal(_start, clock.Now);
    }

    [Fact]
    public void Going_back_in_time_is_refused_and_keeps_the_current_time()
    {
        var clock = new ReplayClock(_start);

        var advanced = clock.TryAdvanceTo(new Timestamp(999));

        Assert.False(advanced);
        Assert.Equal(_start, clock.Now);
    }
}
