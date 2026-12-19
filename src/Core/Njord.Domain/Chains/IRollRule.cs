using Njord.Domain.Instruments;

namespace Njord.Domain.Chains;

/// <summary>
/// When a position moves from one contract of a chain to the next: chosen by each strategy, e.g. a fixed number of
/// trading days before expiry, or when the next contract becomes more active.
/// </summary>
public interface IRollRule
{
    /// <summary>
    /// The first trading day <paramref name="following"/> is held instead of <paramref name="current"/>, held since
    /// <paramref name="heldSince"/>; never after the last trading day of <paramref name="current"/>.
    /// </summary>
    DateOnly RollDate(Instrument current, Instrument following, DateOnly heldSince, ContractActivityTable activity);
}
