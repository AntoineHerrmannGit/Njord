namespace Njord.Contracts;

/// <summary>
/// Type identifiers of the bus messages, gathered in one place so that each is allocated once. Ranges by area:
/// 1–99 bus protocol, 100–199 market data, 200–299 backtests, 300–399 strategies, 400–499 orders and positions
/// (docs/04-protocole-bus.md).
/// </summary>
public static class BusMessageTypeIds
{
    /// <summary><see cref="MarketData.QuoteUpdate"/>.</summary>
    public const ushort QuoteUpdate = 100;

    /// <summary><see cref="MarketData.BookSnapshot"/>.</summary>
    public const ushort BookSnapshot = 101;

    /// <summary><see cref="History.LoadHistory"/>.</summary>
    public const ushort LoadHistory = 110;

    /// <summary><see cref="History.HistoryDayReady"/>.</summary>
    public const ushort HistoryDayReady = 111;

    /// <summary><see cref="History.HistoryLoadFinished"/>.</summary>
    public const ushort HistoryLoadFinished = 112;
}
