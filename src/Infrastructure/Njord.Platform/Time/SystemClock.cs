using System.Diagnostics;
using System.Runtime.CompilerServices;
using Njord.Domain.Time;

namespace Njord.Platform.Time;

/// <summary>
/// Real clock for live trading: UTC time read once at construction, then advanced by the monotonic high-resolution
/// counter (<see cref="Stopwatch"/>). It never goes back, even when the system clock is corrected, and costs one
/// counter read per call: no allocation, no lock, no exception, safe to share between threads.
/// </summary>
/// <remarks>
/// Resolution is that of the counter: 100 ns on Windows, 1 ns on Linux. The clock drifts from the system time by a
/// few parts per million; resynchronisation, outside the hot path, is left for later.
/// </remarks>
public sealed class SystemClock : IClock
{
    private const long NanosecondsPerSecond = 1_000_000_000;
    private const long NanosecondsPerTick = 100;

    private readonly long _anchorNanoseconds;
    private readonly long _anchorTicks;
    private readonly long _nanosecondsPerCounterTick;

    /// <summary>Anchors the clock on the current system time.</summary>
    /// <exception cref="PlatformNotSupportedException">The counter frequency does not divide one second in whole nanoseconds.</exception>
    public SystemClock()
    {
        // The only place allowed to throw: a division-free hot path needs a whole number of nanoseconds per tick.
        if (NanosecondsPerSecond % Stopwatch.Frequency != 0)
        {
            throw new PlatformNotSupportedException($"Stopwatch frequency of {Stopwatch.Frequency} Hz is not supported.");
        }

        _nanosecondsPerCounterTick = NanosecondsPerSecond / Stopwatch.Frequency;
        _anchorTicks = Stopwatch.GetTimestamp();
        _anchorNanoseconds = (DateTime.UtcNow - DateTime.UnixEpoch).Ticks * NanosecondsPerTick;
    }

    /// <inheritdoc />
    public Timestamp Now
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
            => new(_anchorNanoseconds + ((Stopwatch.GetTimestamp() - _anchorTicks) * _nanosecondsPerCounterTick));
    }
}
