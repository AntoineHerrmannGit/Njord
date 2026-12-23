using Njord.Execution.Simulation;

namespace Njord.Backtest.Requests;

/// <summary>An instrument of a <see cref="BacktestRequest"/>.</summary>
public sealed record BacktestInstrumentRequest
{
    /// <summary>The Njord symbol, e.g. <c>EQ:AAPL.US</c>.</summary>
    public required string Symbol { get; init; }

    /// <summary>
    /// A day on which the symbol designates the instrument. Needed only when it does so neither at the end nor at the
    /// start of the backtest.
    /// </summary>
    public DateOnly? SymbolDay { get; init; }

    /// <summary>The data that fills its orders and values its positions, e.g. <c>bars-1m</c>.</summary>
    public required string Prices { get; init; }

    /// <summary>The data the agent sees; the same as <see cref="Prices"/> when left out.</summary>
    public IReadOnlyList<string>? Watched { get; init; }

    /// <summary>The source of its data; that of the backtest when left out.</summary>
    public string? Source { get; init; }

    /// <summary>What its orders cost; must be given, even if empty, for an instrument that can be traded.</summary>
    public CommissionSchedule? Commission { get; init; }
}
