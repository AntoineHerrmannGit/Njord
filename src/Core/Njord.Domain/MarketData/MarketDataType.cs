namespace Njord.Domain.MarketData;

/// <summary>
/// What a series holds: trades, quotes, or bars of one period. Bars of two periods are two types, kept in two series.
/// </summary>
public readonly record struct MarketDataType
{
    private const string BarsPrefix = "bars-";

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

    /// <summary>
    /// Reads a short name as <see cref="ToString"/> writes it, e.g. <c>bars-1m</c>; false when <paramref name="text"/>
    /// names no type.
    /// </summary>
    public static bool TryParse(string? text, out MarketDataType type)
    {
        type = default;
        if (text == "trades")
        {
            type = Trades;
            return true;
        }

        if (text == "quotes")
        {
            type = Quotes;
            return true;
        }

        if (text is null || !text.StartsWith(BarsPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (!MarketData.BarPeriod.TryParse(text[BarsPrefix.Length..], out var period))
        {
            return false;
        }

        type = Bars(period);
        return true;
    }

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

        return $"{BarsPrefix}{BarPeriod}";
    }
}
