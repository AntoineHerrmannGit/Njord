using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Data.Adjustment;

/// <summary>
/// Finds the last price of a stored series before an instant, as known at a date: the price of a trade, the close of a
/// bar, the middle of a quote with both sides. Goes back over the days stored empty, such as week-ends, and stops at a
/// day never stored: an older price could be out of date.
/// </summary>
/// <typeparam name="TEvent">Type of the events of the series.</typeparam>
internal sealed class LastPrices<TEvent>
    where TEvent : struct, IMarketDataEvent
{
    private readonly IMarketDataStore _store;
    private readonly SeriesCoverage _coverage;
    private readonly Timestamp _asOf;

    public LastPrices(IMarketDataStore store, SeriesCoverage coverage, Timestamp asOf)
    {
        _store = store;
        _coverage = coverage;
        _asOf = asOf;
    }

    /// <summary>The last price made before <paramref name="limit"/>; null when the store cannot tell.</summary>
    public async Task<PricedInstant?> FindBeforeAsync(Timestamp limit, CancellationToken cancellationToken)
    {
        var day = DayRange.DayOf(new Timestamp(limit.Nanoseconds - 1));
        var version = _coverage.AsOf(day, _asOf);
        while (version is not null)
        {
            if (version.EventCount > 0)
            {
                var stored = await _store.ReadDayAsync<TEvent>(_coverage.Series, day, _asOf, cancellationToken).ConfigureAwait(false);
                var found = LastIn(stored, limit);
                if (found is not null)
                {
                    return found;
                }
            }

            day = day.AddDays(-1);
            version = _coverage.AsOf(day, _asOf);
        }

        return null;
    }

    private static PricedInstant? LastIn(HistoryDay<TEvent>? day, Timestamp limit)
    {
        if (day is null)
        {
            return null;
        }

        var events = day.Events.Span;
        for (var index = events.Length - 1; index >= 0; index--)
        {
            var current = events[index];
            if (current.EventTime >= limit)
            {
                continue;
            }

            var price = PriceOf(current);
            if (price.IsDefined)
            {
                return new PricedInstant(current.EventTime, price);
            }
        }

        return null;
    }

    private static Price PriceOf(IMarketDataEvent current)
    {
        switch (current)
        {
            case Trade trade:
                return trade.Price;
            case Bar bar:
                return bar.Close;
            case Quote quote when quote.Bid.IsDefined && quote.Ask.IsDefined:
                var middle = (quote.Bid.ToDecimal() + quote.Ask.ToDecimal()) / 2m;
                return Price.FromDecimal(Math.Round(middle, 9, MidpointRounding.AwayFromZero));
            default:
                return Price.Undefined;
        }
    }
}
