using Njord.Domain.Calendars;
using Njord.Domain.Instruments;

namespace Njord.Domain.Chains;

/// <summary>
/// Rolls a fixed number of trading days before the last trading day of the contract, counted with the trading calendar
/// of the product: deterministic, and needs no market data.
/// </summary>
public sealed class DaysBeforeExpiryRoll : IRollRule
{
    private readonly TradingCalendar _calendar;

    /// <summary>Creates the rule.</summary>
    /// <param name="tradingDays">Trading days before the last trading day; 0 rolls on the last trading day.</param>
    /// <param name="calendar">Trading calendar of the product.</param>
    public DaysBeforeExpiryRoll(int tradingDays, TradingCalendar calendar)
    {
        TradingDays = Guard.NonNegative(tradingDays);
        _calendar = Guard.NotNull(calendar);
    }

    /// <summary>Trading days before the last trading day.</summary>
    public int TradingDays { get; }

    /// <inheritdoc />
    public DateOnly RollDate(Instrument current, Instrument following, DateOnly heldSince, ContractActivityTable activity)
    {
        ArgumentNullException.ThrowIfNull(current);
        var rollDate = _calendar.TradingDayOnOrBefore(FutureChain.LastTradingDateOf(current));
        for (var day = 0; day < TradingDays; day++)
        {
            rollDate = _calendar.PreviousTradingDay(rollDate);
        }

        return rollDate;
    }
}
