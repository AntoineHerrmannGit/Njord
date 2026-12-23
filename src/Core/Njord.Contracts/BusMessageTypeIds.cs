namespace Njord.Contracts;

/// <summary>
/// Type identifiers of the bus messages, gathered in one place so that each is allocated once. Ranges by area:
/// 1–99 bus protocol, 100–199 market data, 200–299 backtests, 300–399 strategies, 400–499 orders and positions,
/// 500–599 instrument reference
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

    /// <summary><see cref="History.HistoryLoadStarted"/>.</summary>
    public const ushort HistoryLoadStarted = 113;

    /// <summary><see cref="Backtests.RunBacktest"/>.</summary>
    public const ushort RunBacktest = 200;

    /// <summary><see cref="Backtests.StopBacktest"/>.</summary>
    public const ushort StopBacktest = 201;

    /// <summary><see cref="Backtests.BacktestStarted"/>.</summary>
    public const ushort BacktestStarted = 202;

    /// <summary><see cref="Backtests.BacktestProgressed"/>.</summary>
    public const ushort BacktestProgressed = 203;

    /// <summary><see cref="Backtests.BacktestFinished"/>.</summary>
    public const ushort BacktestFinished = 204;

    /// <summary><see cref="Reference.ResolveInstrument"/>.</summary>
    public const ushort ResolveInstrument = 500;

    /// <summary><see cref="Reference.ResolvedInstrument"/>.</summary>
    public const ushort ResolvedInstrument = 501;

    /// <summary><see cref="Reference.SearchInstruments"/>.</summary>
    public const ushort SearchInstruments = 502;

    /// <summary><see cref="Reference.InstrumentSearchResult"/>.</summary>
    public const ushort InstrumentSearchResult = 503;

    /// <summary><see cref="Reference.ImportInstruments"/>.</summary>
    public const ushort ImportInstruments = 510;

    /// <summary><see cref="Reference.InstrumentImportFinished"/>.</summary>
    public const ushort InstrumentImportFinished = 511;

    /// <summary><see cref="Reference.UpdateCorporateActions"/>.</summary>
    public const ushort UpdateCorporateActions = 520;

    /// <summary><see cref="Reference.CorporateActionsUpdated"/>.</summary>
    public const ushort CorporateActionsUpdated = 521;
}
