using Njord.Domain.Time;

namespace Njord.Connector.Massive.Tests;

public sealed class CallPacerTests
{
    private static readonly Timestamp _start = new(1_000_000_000_000);

    [Fact]
    public void Calls_within_the_limit_go_at_once_and_the_next_waits_for_the_oldest_to_leave_the_minute()
    {
        var pacer = new CallPacer(5);

        var waits = Enumerable.Range(0, 5).Select(call => pacer.Reserve(_start + TimeSpanNs.FromSeconds(call))).ToList();
        var sixth = pacer.Reserve(_start + TimeSpanNs.FromSeconds(10));
        var seventh = pacer.Reserve(_start + TimeSpanNs.FromSeconds(10));

        Assert.All(waits, wait => Assert.Equal(TimeSpanNs.Zero, wait));
        Assert.Equal(TimeSpanNs.FromSeconds(50), sixth);
        Assert.Equal(TimeSpanNs.FromSeconds(51), seventh);
    }

    [Fact]
    public void Calls_a_minute_apart_never_wait()
    {
        var pacer = new CallPacer(1);

        Assert.Equal(TimeSpanNs.Zero, pacer.Reserve(_start));
        Assert.Equal(TimeSpanNs.Zero, pacer.Reserve(_start + TimeSpanNs.FromSeconds(60)));
    }

    [Fact]
    public void Plan_without_limit_never_waits()
    {
        var pacer = new CallPacer(null);

        Assert.All(Enumerable.Range(0, 100), _ => Assert.Equal(TimeSpanNs.Zero, pacer.Reserve(_start)));
    }

    [Fact]
    public void Limit_must_be_positive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CallPacer(0));
    }
}
