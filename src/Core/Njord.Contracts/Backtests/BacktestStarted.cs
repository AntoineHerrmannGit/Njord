using Njord.Serialization;

namespace Njord.Contracts.Backtests;

/// <summary>A backtest starts: it has its process.</summary>
/// <param name="BacktestId">The backtest.</param>
[BusMessage(BusMessageTypeIds.BacktestStarted)]
public sealed partial record BacktestStarted(Guid BacktestId);
