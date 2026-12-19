using Njord.Domain.Time;

namespace Njord.Domain.Instruments;

/// <summary>
/// A bitemporal point of view on the reference data: the instant the data describes (<see cref="ValidAt"/>) and the
/// instant of knowledge (<see cref="KnownAt"/>): only what Njord had recorded by then is seen. A backtest replays a past
/// date with today's knowledge, corrections included, or exactly as known on the day it first ran.
/// </summary>
/// <param name="ValidAt">The instant the reference data describes.</param>
/// <param name="KnownAt">The instant of knowledge: versions recorded later are ignored.</param>
public readonly record struct PointInTime(Timestamp ValidAt, Timestamp KnownAt)
{
    /// <summary>The reference data at <paramref name="validAt"/>, with everything recorded so far.</summary>
    public static PointInTime WithLatestKnowledge(Timestamp validAt)
        => new(validAt, Timestamp.MaxValue);

    /// <summary>Text such as <c>valid at 2019-03-01T00:00:00.000000000Z, known at 2020-01-01T00:00:00.000000000Z</c>.</summary>
    public override string ToString()
        => KnownAt == Timestamp.MaxValue ? $"valid at {ValidAt}, latest knowledge" : $"valid at {ValidAt}, known at {KnownAt}";
}
