using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>
/// A corporate action placed in time: before the first price of its ex-date, extended hours included, and after the
/// last bar of the day before, which still has the old price.
/// </summary>
/// <param name="EffectiveAt">The instant it takes effect.</param>
/// <param name="Action">The action.</param>
public sealed record ScheduledCorporateAction(Timestamp EffectiveAt, CorporateAction Action)
{
    /// <summary>
    /// Places <paramref name="action"/> on its ex-date, or on the next trading day of <paramref name="calendar"/>: at
    /// midnight on the clocks of the market, but not before midnight UTC, when the daily bar of the day before is known,
    /// and at the opening at the latest. At midnight UTC for an instrument without calendar.
    /// </summary>
    public static ScheduledCorporateAction Of(CorporateAction action, TradingCalendar? calendar)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (calendar is null)
        {
            return new ScheduledCorporateAction(MidnightUtcOf(action.ExDate), action);
        }

        var tradingDay = calendar.IsTradingDay(action.ExDate) ? action.ExDate : calendar.NextTradingDay(action.ExDate);
        var effectiveAt = calendar.MidnightOf(tradingDay);
        var previousDailyBarKnownAt = MidnightUtcOf(tradingDay);
        if (effectiveAt < previousDailyBarKnownAt)
        {
            effectiveAt = previousDailyBarKnownAt;
        }

        var opening = calendar.SessionsOn(tradingDay)[0].Open;
        if (effectiveAt > opening)
        {
            effectiveAt = opening;
        }

        return new ScheduledCorporateAction(effectiveAt, action);
    }

    private static Timestamp MidnightUtcOf(DateOnly day)
        => Timestamp.FromDateTime(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
}
