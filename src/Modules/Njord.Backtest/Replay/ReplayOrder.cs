using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>
/// Place of an event in a replay: the instant it became known, then a fixed order between events of the same instant,
/// so that a replay always gives the same sequence.
/// </summary>
/// <param name="KnownAt">When the event became known.</param>
/// <param name="Rank">Order between kinds of events.</param>
/// <param name="Position">Position of the source: that of the series in the plan, or of the calendar in its set.</param>
internal readonly record struct ReplayOrder(Timestamp KnownAt, ReplayRank Rank, int Position) : IComparable<ReplayOrder>
{
    /// <inheritdoc />
    public int CompareTo(ReplayOrder other)
    {
        var byTime = KnownAt.CompareTo(other.KnownAt);
        if (byTime != 0)
        {
            return byTime;
        }

        if (Rank != other.Rank)
        {
            return Rank < other.Rank ? -1 : 1;
        }

        return Position.CompareTo(other.Position);
    }
}
