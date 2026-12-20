using System.Diagnostics;
using Njord.Domain.Time;

namespace Njord.Benchmarks;

/// <summary>
/// The high-resolution counter of the machine, in nanoseconds. Every process of a measure reads the same counter, so
/// that the time an event was sent, read by its receiver in another process, gives its latency. Not a date: only
/// differences mean something.
/// </summary>
internal sealed class CounterClock : IClock
{
    private readonly long _nanosecondsPerTick = 1_000_000_000 / Stopwatch.Frequency;

    public Timestamp Now
        => new(Stopwatch.GetTimestamp() * _nanosecondsPerTick);
}
