using Njord.Serialization;

namespace Njord.Contracts.Backtests;

/// <summary>A backtest is over: the last message published for it.</summary>
/// <param name="BacktestId">The backtest.</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="Problems">What prevented it or went wrong, for a person to read; empty when it succeeded.</param>
/// <param name="Missing">The history to load first, with <see cref="History.LoadHistory"/>.</param>
/// <param name="Summary">The main results; null unless it succeeded.</param>
[BusMessage(BusMessageTypeIds.BacktestFinished)]
public sealed partial record BacktestFinished(
    Guid BacktestId,
    BacktestOutcome Outcome,
    IReadOnlyList<string> Problems,
    IReadOnlyList<MissingBacktestHistory> Missing,
    BacktestSummary? Summary);
