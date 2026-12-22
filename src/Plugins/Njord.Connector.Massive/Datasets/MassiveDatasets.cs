using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Connector.Massive.Datasets;

/// <summary>The dataset of each type of event, for each class of instrument.</summary>
internal static class MassiveDatasets
{
    private static readonly TradesDataset _trades = new();
    private static readonly QuotesDataset _quotes = new();
    private static readonly BarsDataset _bars = new();
    private static readonly FutureTradesDataset _futureTrades = new();
    private static readonly FutureQuotesDataset _futureQuotes = new();
    private static readonly FutureBarsDataset _futureBars = new();

    /// <summary>The dataset that serves the events of <paramref name="instrumentClass"/>; null when Massive has none.</summary>
    public static IMassiveDataset<TEvent>? Find<TEvent>(NjordSymbolClass instrumentClass)
        where TEvent : struct, IMarketDataEvent
        => (IMassiveDataset<TEvent>?)FindDataset(typeof(TEvent), instrumentClass);

    private static object? FindDataset(Type eventType, NjordSymbolClass instrumentClass)
    {
        switch (instrumentClass)
        {
            case NjordSymbolClass.Equity:
            case NjordSymbolClass.Etf:
            case NjordSymbolClass.Option:
                return Choose(eventType, _trades, _quotes, _bars);
            case NjordSymbolClass.Fx:
                return Choose(eventType, null, _quotes, _bars);
            case NjordSymbolClass.Index:
                return Choose(eventType, null, null, _bars);
            case NjordSymbolClass.Future:
                return Choose(eventType, _futureTrades, _futureQuotes, _futureBars);
            default:
                return null;
        }
    }

    private static object? Choose(Type eventType, IMassiveDataset<Trade>? trades, IMassiveDataset<Quote>? quotes, IMassiveDataset<Bar>? bars)
    {
        if (eventType == typeof(Trade))
        {
            return trades;
        }

        if (eventType == typeof(Quote))
        {
            return quotes;
        }

        if (eventType == typeof(Bar))
        {
            return bars;
        }

        throw new ArgumentException($"Massive offers no {eventType.Name}.", nameof(eventType));
    }
}
