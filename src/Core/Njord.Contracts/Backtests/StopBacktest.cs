using Njord.Serialization;

namespace Njord.Contracts.Backtests;

/// <summary>
/// Command to the Host: stop a backtest, running or still waiting. Refused when there is none of this identifier. Its
/// <see cref="BacktestFinished"/> follows; nothing is kept of it.
/// </summary>
/// <param name="BacktestId">The backtest.</param>
[BusMessage(BusMessageTypeIds.StopBacktest)]
public sealed partial record StopBacktest(Guid BacktestId);
