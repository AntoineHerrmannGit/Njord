using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Execution.Simulation;
using Njord.Portfolio.Derivatives;

namespace Njord.Backtest.Preparation;

/// <summary>
/// Everything that decides the result of a backtest, except the agent: the same definition and the same agent always
/// give the same result (BT-08).
/// </summary>
public sealed record BacktestDefinition
{
    /// <summary>The instruments: those traded, and those only watched, such as the index of an option.</summary>
    public required IReadOnlyList<Instrument> Instruments { get; init; }

    /// <summary>
    /// For each instrument, the one series that fills its orders and values its positions. The agent sees it only when
    /// it is also watched.
    /// </summary>
    public required IReadOnlyDictionary<InstrumentId, SeriesKey> PriceSeries { get; init; }

    /// <summary>The series the agent sees.</summary>
    public required IReadOnlyList<SeriesKey> WatchedSeries { get; init; }

    /// <summary>First and last day, in UTC, both included.</summary>
    public required DayRange Days { get; init; }

    /// <summary>Date of knowledge: later corrections of the history and of the corporate actions are ignored.</summary>
    public required Timestamp AsOf { get; init; }

    /// <summary>The cash at the start; the results are in its currency.</summary>
    public required Money InitialCash { get; init; }

    /// <summary>What each instrument traded costs, even if it is free.</summary>
    public required IReadOnlyDictionary<InstrumentId, CommissionSchedule> Commissions { get; init; }

    /// <summary>How orders are filled.</summary>
    public FillSettings Fills { get; init; } = new();

    /// <summary>Time an order takes to reach the market.</summary>
    public TimeSpanNs OrderDelay { get; init; } = TimeSpanNs.Zero;

    /// <summary>How futures and options end.</summary>
    public DerivativeSettings Derivatives { get; init; } = new();
}
