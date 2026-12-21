using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Benchmarks.Storage;

/// <summary>
/// A realistic day of a liquid stock, always the same: trades and quotes spread over the 6.5 hours of a US session,
/// prices walking by cents around 250, nanosecond timestamps, and one quote in a thousand with an empty side.
/// </summary>
internal static class MarketDayGenerator
{
    public static readonly InstrumentId Instrument = new(1842);

    public static readonly DateOnly Day = new(2026, 12, 14);

    private const long SessionNanoseconds = 23_400L * 1_000_000_000L;

    public static Timestamp SessionOpen
        => DayRange.StartOf(Day) + TimeSpanNs.FromSeconds((14 * 3_600) + (30 * 60));

    public static Trade[] Trades(int count)
    {
        var random = new Random(42);
        var trades = new Trade[count];
        var priceInCents = 25_000L;
        for (var index = 0; index < count; index++)
        {
            var time = TimeAt(index, count, random);
            priceInCents += random.Next(-1, 2);
            var price = new Price(priceInCents * 10_000_000L);
            var size = Quantity.FromDecimal(random.Next(1, 50) * 10);
            trades[index] = new Trade(Instrument, time, time + new TimeSpanNs(random.Next(50_000, 400_000)), price, size);
        }

        return trades;
    }

    public static Quote[] Quotes(int count)
    {
        var random = new Random(7);
        var quotes = new Quote[count];
        var bidInCents = 24_999L;
        for (var index = 0; index < count; index++)
        {
            var time = TimeAt(index, count, random);
            bidInCents += random.Next(-1, 2);
            var bid = new Price(bidInCents * 10_000_000L);
            var ask = new Price((bidInCents + random.Next(1, 3)) * 10_000_000L);
            var bidSize = Quantity.FromDecimal(random.Next(1, 20) * 100);
            var askSize = Quantity.FromDecimal(random.Next(1, 20) * 100);
            if (index % 1_000 == 999)
            {
                ask = Price.Undefined;
                askSize = Quantity.Zero;
            }

            quotes[index] = new Quote(Instrument, time, time + new TimeSpanNs(random.Next(50_000, 400_000)), bid, bidSize, ask, askSize);
        }

        return quotes;
    }

    private static Timestamp TimeAt(int index, int count, Random random)
    {
        var spacing = SessionNanoseconds / count;
        var jitter = random.NextInt64(0, Math.Max(1, spacing / 2));
        return SessionOpen + new TimeSpanNs((index * spacing) + jitter);
    }
}
