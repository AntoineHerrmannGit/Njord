using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Execution.Simulation;

namespace Njord.Backtest.Results;

/// <summary>An instrument of a backtest, as its manifest keeps it.</summary>
/// <param name="Id">Its identity.</param>
/// <param name="Name">Its name.</param>
/// <param name="AssetClass">Its class.</param>
/// <param name="Currency">Currency of its prices.</param>
/// <param name="PriceSeries">The series that filled its orders and valued its positions.</param>
/// <param name="Commission">What it cost; null when it was only watched.</param>
public sealed record InstrumentSummary(
    InstrumentId Id, string Name, AssetClass AssetClass, Currency Currency, SeriesKey PriceSeries, CommissionSchedule? Commission);
