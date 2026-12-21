namespace Njord.Domain.MarketData;

/// <summary>
/// What a series holds: trades, quotes, or bars of one period. Bars of two periods are two types, kept in two series.
/// </summary>
public readonly record struct MarketDataType
{
    private MarketDataType(MarketDataKind kind, BarPeriod? barPeriod)
    {
        Kind = kind;
        BarPeriod = barPeriod;
    }

    /// <summary>Trades.</summary>
    public static MarketDataType Trades
        => new(MarketDataKind.Trades, null);

    /// <summary>Best bid and offer.</summary>
    public static MarketDataType Quotes
        => new(MarketDataKind.Quotes, null);

    /// <summary>The kind of data.</summary>
    public MarketDataKind Kind { get; }

    /// <summary>Length of the bars; null unless <see cref="Kind"/> is <see cref="MarketDataKind.Bars"/>.</summary>
    public BarPeriod? BarPeriod { get; }

    /// <summary>Bars of <paramref name="period"/>.</summary>
    public static MarketDataType Bars(BarPeriod period)
        => new(MarketDataKind.Bars, period);

    /// <summary>Short name used in the names of series and files: <c>trades</c>, <c>quotes</c>, <c>bars-1m</c>…</summary>
    public override string ToString()
    {
        if (Kind == MarketDataKind.Trades)
        {
            return "trades";
        }

        if (Kind == MarketDataKind.Quotes)
        {
            return "quotes";
        }

        return $"bars-{BarPeriod}";
    }
}
