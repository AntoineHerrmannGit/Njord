using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Backtest.Preparation;

/// <summary>The days on which an instrument exists: the only ones that can have a history.</summary>
internal static class InstrumentLife
{
    /// <summary>
    /// The days of <paramref name="days"/> from the listing of <paramref name="instrument"/> to its delisting or its last
    /// trading day; null when there is none.
    /// </summary>
    public static DayRange? Within(Instrument instrument, DayRange days)
    {
        var first = DayRange.DayOf(instrument.Listing.From);
        if (first < days.First)
        {
            first = days.First;
        }

        var last = days.Last;
        if (instrument.Listing.Until is not null)
        {
            var lastInstant = new Timestamp(instrument.Listing.Until.Value.Nanoseconds - 1);
            last = Earliest(last, DayRange.DayOf(lastInstant));
        }

        if (instrument.Terms is FutureTerms future)
        {
            last = Earliest(last, future.LastTradingDate);
        }
        else if (instrument.Terms is OptionTerms option)
        {
            last = Earliest(last, option.ExpiryDate);
        }

        return last < first ? null : new DayRange(first, last);
    }

    private static DateOnly Earliest(DateOnly left, DateOnly right)
        => left < right ? left : right;
}
