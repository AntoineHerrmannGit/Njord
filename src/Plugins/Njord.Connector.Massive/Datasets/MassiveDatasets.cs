using Njord.Domain.MarketData;

namespace Njord.Connector.Massive.Datasets;

/// <summary>The dataset of each type of event.</summary>
internal static class MassiveDatasets
{
    private static readonly TradesDataset _trades = new();
    private static readonly QuotesDataset _quotes = new();
    private static readonly BarsDataset _bars = new();

    public static IMassiveDataset<TEvent> For<TEvent>()
        where TEvent : struct, IMarketDataEvent
    {
        if (typeof(TEvent) == typeof(Trade))
        {
            return (IMassiveDataset<TEvent>)(object)_trades;
        }

        if (typeof(TEvent) == typeof(Quote))
        {
            return (IMassiveDataset<TEvent>)(object)_quotes;
        }

        if (typeof(TEvent) == typeof(Bar))
        {
            return (IMassiveDataset<TEvent>)(object)_bars;
        }

        throw new ArgumentException($"Massive offers no {typeof(TEvent).Name}.", nameof(TEvent));
    }
}
