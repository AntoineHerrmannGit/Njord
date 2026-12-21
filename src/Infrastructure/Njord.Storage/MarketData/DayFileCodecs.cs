using Njord.Domain.MarketData;

namespace Njord.Storage.MarketData;

/// <summary>The codec of each type of event.</summary>
internal static class DayFileCodecs
{
    private static readonly TradeFileCodec _trades = new();
    private static readonly QuoteFileCodec _quotes = new();
    private static readonly BarFileCodec _bars = new();

    public static IDayFileCodec<TEvent> For<TEvent>()
        where TEvent : struct, IMarketDataEvent
    {
        if (typeof(TEvent) == typeof(Trade))
        {
            return (IDayFileCodec<TEvent>)(object)_trades;
        }

        if (typeof(TEvent) == typeof(Quote))
        {
            return (IDayFileCodec<TEvent>)(object)_quotes;
        }

        if (typeof(TEvent) == typeof(Bar))
        {
            return (IDayFileCodec<TEvent>)(object)_bars;
        }

        throw new ArgumentException($"{typeof(TEvent).Name} has no day file codec.", nameof(TEvent));
    }
}
