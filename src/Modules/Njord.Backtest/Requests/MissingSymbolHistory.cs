using Njord.Backtest.Replay;
using Njord.Domain.Instruments;

namespace Njord.Backtest.Requests;

/// <summary>History to load before a backtest, with the symbol to ask it by.</summary>
/// <param name="Symbol">The symbol of the instrument.</param>
/// <param name="SymbolDay">A day on which it designates the instrument.</param>
/// <param name="History">The days, and why they cannot be used.</param>
public sealed record MissingSymbolHistory(NjordSymbol Symbol, DateOnly SymbolDay, MissingHistory History);
