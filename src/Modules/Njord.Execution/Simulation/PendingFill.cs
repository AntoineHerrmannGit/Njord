using Njord.Domain.Time;
using Njord.Domain.Trading;

namespace Njord.Execution.Simulation;

/// <summary>What the current data does to an order, waiting for its turn.</summary>
/// <param name="Order">The order.</param>
/// <param name="TermsSince">Terms the decision was made on: an order amended meanwhile is left for the next data.</param>
/// <param name="Decision">What the fill model decided.</param>
internal readonly record struct PendingFill(OrderId Order, Timestamp TermsSince, FillDecision Decision) : IComparable<PendingFill>
{
    /// <summary>Compares by moment inside the bar, then by age of the order.</summary>
    public int CompareTo(PendingFill other)
    {
        var byMoment = ((int)Decision.Moment).CompareTo((int)other.Decision.Moment);
        return byMoment != 0 ? byMoment : Order.Value.CompareTo(other.Order.Value);
    }
}
