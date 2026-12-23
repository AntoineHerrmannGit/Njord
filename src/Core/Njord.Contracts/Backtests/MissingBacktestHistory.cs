namespace Njord.Contracts.Backtests;

/// <summary>Consecutive days of history that a backtest needs, as <see cref="History.LoadHistory"/> asks for them.</summary>
/// <param name="Symbol">The symbol of the instrument.</param>
/// <param name="SymbolDay">A day on which it designates the instrument.</param>
/// <param name="DataType">The type of data.</param>
/// <param name="Source">The source.</param>
/// <param name="FirstDay">The first UTC day, included.</param>
/// <param name="LastDay">The last UTC day, included.</param>
/// <param name="IsIncomplete">True when the days were loaded before their source had finished them.</param>
public sealed record MissingBacktestHistory(
    string Symbol, DateOnly SymbolDay, string DataType, string Source, DateOnly FirstDay, DateOnly LastDay, bool IsIncomplete);
