using Njord.Domain.Calendars;
using Njord.Domain.Instruments;

namespace Njord.Domain.Chains;

/// <summary>
/// Rolls the trading day after the next contract becomes more active than the current one (volume or open interest),
/// as observed at the end of a day, so the decision uses no future data. Rolls at the latest a fixed number of trading
/// days before expiry when no crossover is observed, or when activity is missing.
/// </summary>
public sealed class ActivityCrossoverRoll : IRollRule
{
    private readonly TradingCalendar _calendar;
    private readonly DaysBeforeExpiryRoll _deadline;

    /// <summary>Creates the rule.</summary>
    /// <param name="measure">The activity compared.</param>
    /// <param name="latestTradingDaysBeforeExpiry">Trading days before the last trading day by which the roll happens anyway.</param>
    /// <param name="calendar">Trading calendar of the product.</param>
    public ActivityCrossoverRoll(ActivityMeasure measure, int latestTradingDaysBeforeExpiry, TradingCalendar calendar)
    {
        Measure = Guard.Defined(measure);
        _calendar = Guard.NotNull(calendar);
        _deadline = new DaysBeforeExpiryRoll(latestTradingDaysBeforeExpiry, calendar);
    }

    /// <summary>The activity compared.</summary>
    public ActivityMeasure Measure { get; }

    /// <inheritdoc />
    public DateOnly RollDate(Instrument current, Instrument following, DateOnly heldSince, ContractActivityTable activity)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(following);
        ArgumentNullException.ThrowIfNull(activity);
        var deadline = _deadline.RollDate(current, following, heldSince, activity);
        var observed = _calendar.TradingDayOnOrBefore(heldSince);
        while (observed < deadline)
        {
            var followingIsMoreActive = activity.TryGet(current.Id, observed, out var currentActivity)
                && activity.TryGet(following.Id, observed, out var followingActivity)
                && followingActivity.Of(Measure) > currentActivity.Of(Measure);
            if (followingIsMoreActive)
            {
                var rollDate = _calendar.NextTradingDay(observed);
                return rollDate < deadline ? rollDate : deadline;
            }

            observed = _calendar.NextTradingDay(observed);
        }

        return deadline;
    }
}
