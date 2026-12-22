using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.Adjustment;

/// <summary>Adjusts the events of a day of history, each by the factors of the market day it belongs to.</summary>
internal sealed class EventAdjuster
{
    private readonly PriceAdjustmentSchedule _schedule;
    private readonly MarketDays _marketDays;
    private DateOnly _day;
    private DayAdjustment _adjustment;

    public EventAdjuster(PriceAdjustmentSchedule schedule, MarketDays marketDays)
    {
        _schedule = schedule;
        _marketDays = marketDays;
        _day = DateOnly.MinValue;
        _adjustment = schedule.AdjustmentOn(_day);
    }

    /// <summary>A copy of <paramref name="events"/>, adjusted; the original, maybe shared by a cache, is left as is.</summary>
    public ReadOnlyMemory<TEvent> Adjust<TEvent>(ReadOnlyMemory<TEvent> events)
        where TEvent : struct, IMarketDataEvent
    {
        var adjusted = events.ToArray();
        switch ((object)adjusted)
        {
            case Trade[] trades:
                for (var index = 0; index < trades.Length; index++)
                {
                    trades[index] = AdjustmentAt(trades[index].EventTime).ApplyTo(trades[index]);
                }

                break;
            case Quote[] quotes:
                for (var index = 0; index < quotes.Length; index++)
                {
                    quotes[index] = AdjustmentAt(quotes[index].EventTime).ApplyTo(quotes[index]);
                }

                break;
            case Bar[] bars:
                for (var index = 0; index < bars.Length; index++)
                {
                    bars[index] = AdjustmentAt(bars[index].EventTime).ApplyTo(bars[index]);
                }

                break;
            default:
                throw new NotSupportedException($"{typeof(TEvent).Name} cannot be adjusted.");
        }

        return adjusted;
    }

    /// <summary>The factors at <paramref name="time"/>, computed again only when the market day changes.</summary>
    private DayAdjustment AdjustmentAt(Timestamp time)
    {
        var day = _marketDays.DayOf(time);
        if (day != _day)
        {
            _day = day;
            _adjustment = _schedule.AdjustmentOn(day);
        }

        return _adjustment;
    }
}
