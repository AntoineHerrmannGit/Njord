using Njord.Data.History;
using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.Adjustment;

/// <summary>The days of an adjusted history, read one by one as they are enumerated; or why they cannot be had.</summary>
/// <typeparam name="TEvent">Type of the events.</typeparam>
/// <param name="Days">The days, in order, adjusted; empty on failure.</param>
/// <param name="Failure">Why the days cannot be had; null on success.</param>
/// <param name="ReferenceDay">The market day whose prices are as traded; null when nothing was adjusted for, or no price was read.</param>
/// <param name="AppliedFactors">The factors applied, by ex-date.</param>
/// <param name="SkippedActions">
/// The actions left out because a price they need is missing, such as the close before a dividend: the series jumps there.
/// </param>
/// <param name="ActionsCheckedAt">
/// When the source of the series was last asked for the corporate actions of the instrument; null if never, and then
/// some may be missing.
/// </param>
public sealed record AdjustedHistoryResult<TEvent>(
    IAsyncEnumerable<HistoryDay<TEvent>> Days,
    HistoryFailure? Failure,
    DateOnly? ReferenceDay,
    IReadOnlyList<AdjustmentFactor> AppliedFactors,
    IReadOnlyList<CorporateAction> SkippedActions,
    Timestamp? ActionsCheckedAt)
    where TEvent : struct, IMarketDataEvent
{
    /// <summary>True when every day asked for is available.</summary>
    public bool IsSuccess
        => Failure is null;
}
