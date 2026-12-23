using Njord.Backtest.Replay;
using Njord.Backtest.Running;

namespace Njord.Backtest.Preparation;

/// <summary>A backtest ready to run, or everything that prevents it.</summary>
public sealed record BacktestPreparationResult
{
    private BacktestPreparationResult(PreparedBacktest? backtest, IReadOnlyList<string> problems, IReadOnlyList<MissingHistory> missing)
    {
        Backtest = backtest;
        Problems = problems;
        Missing = missing;
    }

    /// <summary>The backtest; null when something prevents it.</summary>
    public PreparedBacktest? Backtest { get; }

    /// <summary>What is wrong in the definition, for the user.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>The history to load first; looked for only once the definition is right.</summary>
    public IReadOnlyList<MissingHistory> Missing { get; }

    /// <summary>The backtest can run.</summary>
    public static BacktestPreparationResult Ready(PreparedBacktest backtest)
        => new(backtest, [], []);

    /// <summary>The definition is wrong.</summary>
    public static BacktestPreparationResult Refused(IReadOnlyList<string> problems)
        => new(null, problems, []);

    /// <summary>The local history lacks some days.</summary>
    public static BacktestPreparationResult Lacking(IReadOnlyList<MissingHistory> missing)
        => new(null, [], missing);
}
