namespace Njord.Contracts.Backtests;

/// <summary>A line of JSON that a Worker writes on its standard output: one message, which the Host publishes on the bus.</summary>
/// <param name="Progressed">How far it is; null on the last line.</param>
/// <param name="Finished">How it ended: the last line; null before.</param>
public sealed record BacktestWorkerOutput(BacktestProgressed? Progressed, BacktestFinished? Finished);
