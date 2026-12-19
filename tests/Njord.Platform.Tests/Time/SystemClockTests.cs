using Njord.Domain.Time;
using Njord.Platform.Time;

namespace Njord.Platform.Tests.Time;

public sealed class SystemClockTests
{
    private const int Reads = 100_000;

    [Fact]
    public void Clock_shows_the_system_time()
    {
        var clock = new SystemClock();

        var drift = clock.Now - Timestamp.FromDateTime(DateTime.UtcNow);

        Assert.True(drift < TimeSpanNs.FromSeconds(1) && drift > -TimeSpanNs.FromSeconds(1), $"Drift of {drift}.");
    }

    [Fact]
    public void Clock_never_goes_back()
    {
        var clock = new SystemClock();
        var previous = clock.Now;

        for (var read = 0; read < Reads; read++)
        {
            var now = clock.Now;
            Assert.True(now >= previous, $"Clock went back from {previous} to {now}.");
            previous = now;
        }
    }

    [Fact]
    public void Reading_the_clock_does_not_allocate()
    {
        var clock = new SystemClock();
        _ = clock.Now;
        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var read = 0; read < Reads; read++)
        {
            _ = clock.Now;
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
