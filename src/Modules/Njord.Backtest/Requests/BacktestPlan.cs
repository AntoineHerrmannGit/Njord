using Njord.Backtest.Preparation;
using Njord.Domain.Instruments;

namespace Njord.Backtest.Requests;

/// <summary>What a <see cref="BacktestRequest"/> means, or everything that prevents it.</summary>
/// <param name="Definition">The backtest; null when there are problems.</param>
/// <param name="Symbols">The symbol each instrument was asked by, and a day on which it designates it.</param>
/// <param name="Problems">What is wrong, for the user.</param>
public sealed record BacktestPlan(
    BacktestDefinition? Definition,
    IReadOnlyDictionary<InstrumentId, (NjordSymbol Symbol, DateOnly Day)> Symbols,
    IReadOnlyList<string> Problems);
