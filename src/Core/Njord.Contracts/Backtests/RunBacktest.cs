using Njord.Serialization;

namespace Njord.Contracts.Backtests;

/// <summary>
/// Command to the Host: run a backtest in a process of its own (BT-01). The Host acknowledges at once, then publishes
/// <see cref="BacktestStarted"/> when a process is free, <see cref="BacktestProgressed"/> on the way and
/// <see cref="BacktestFinished"/> at the end, on the topics of <see cref="BacktestTopics"/>. Subscribe to them before
/// sending. The results are files of the data folder, <c>runs/&lt;id&gt;/</c>, and never travel on the bus.
/// </summary>
/// <param name="BacktestId">Chosen by the sender; also the name of the folder of the results, without dashes. Unique.</param>
/// <param name="Request">What to run, in the JSON of the file of <c>Njord.Host run-backtest</c> (docs/06-backtest.md).</param>
[BusMessage(BusMessageTypeIds.RunBacktest)]
public sealed partial record RunBacktest(Guid BacktestId, string Request);
