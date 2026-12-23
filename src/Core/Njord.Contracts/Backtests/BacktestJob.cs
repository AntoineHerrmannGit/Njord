namespace Njord.Contracts.Backtests;

/// <summary>
/// What the Host gives to the Worker it starts, as one line of JSON on its standard input. The Host then keeps this input
/// open: once it is closed, by the Host or by its end, the Worker stops.
/// </summary>
/// <param name="BacktestId">The backtest.</param>
/// <param name="Request">What to run, see <see cref="RunBacktest.Request"/>.</param>
/// <param name="Configuration">The configuration of the Host the Worker needs: data folder and market rules.</param>
public sealed record BacktestJob(Guid BacktestId, string Request, IReadOnlyDictionary<string, string?> Configuration);
