using Njord.Execution.Simulation;
using Njord.Portfolio.Derivatives;

namespace Njord.Backtest.Requests;

/// <summary>
/// A backtest as a user writes it, in a JSON file or in a command of the bus: instruments are named by their symbols.
/// <see cref="BacktestRequestReader"/> reads it.
/// </summary>
public sealed record BacktestRequest
{
    /// <summary>What the user calls it, kept with the results.</summary>
    public string? Name { get; init; }

    /// <summary>The agent that trades, e.g. <c>buy-and-hold</c>.</summary>
    public required string Agent { get; init; }

    /// <summary>The parameters of the agent.</summary>
    public IReadOnlyDictionary<string, string> Parameters { get; init; } = new Dictionary<string, string>();

    /// <summary>First UTC day, included.</summary>
    public required DateOnly FirstDay { get; init; }

    /// <summary>Last UTC day, included; it must be over.</summary>
    public required DateOnly LastDay { get; init; }

    /// <summary>
    /// Date of knowledge of the data; now when left out. Giving that of an earlier backtest runs it again on the same
    /// data (BT-08).
    /// </summary>
    public DateTimeOffset? AsOf { get; init; }

    /// <summary>The cash at the start.</summary>
    public required decimal InitialCash { get; init; }

    /// <summary>The currency of the cash and of the results.</summary>
    public required string Currency { get; init; }

    /// <summary>The source of the data, e.g. <c>MASSIVE</c>, unless an instrument names another one.</summary>
    public string? Source { get; init; }

    /// <summary>The instruments traded or watched.</summary>
    public required IReadOnlyList<BacktestInstrumentRequest> Instruments { get; init; }

    /// <summary>How orders are filled.</summary>
    public FillSettings Fills { get; init; } = new();

    /// <summary>Time an order takes to reach the market.</summary>
    public TimeSpan OrderDelay { get; init; }

    /// <summary>How futures and options end.</summary>
    public DerivativeSettings Derivatives { get; init; } = new();
}
