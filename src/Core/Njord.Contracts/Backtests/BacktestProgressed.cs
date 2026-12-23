using Njord.Serialization;

namespace Njord.Contracts.Backtests;

/// <summary>How far a backtest is; published a few times a second at most, and not at all by a short one.</summary>
/// <param name="BacktestId">The backtest.</param>
/// <param name="Day">The simulated day it reaches.</param>
/// <param name="Fraction">The part of the days already reached, from 0 to 1.</param>
[BusMessage(BusMessageTypeIds.BacktestProgressed)]
public sealed partial record BacktestProgressed(Guid BacktestId, DateOnly Day, double Fraction);
