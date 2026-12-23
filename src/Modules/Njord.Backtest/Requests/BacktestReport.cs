using Njord.Backtest.Results;

namespace Njord.Backtest.Requests;

/// <summary>How a <see cref="BacktestRequest"/> ended.</summary>
/// <param name="Result">The results, already kept; null when it did not run.</param>
/// <param name="Problems">What is wrong in the request, for the user.</param>
/// <param name="Missing">The history to load first.</param>
public sealed record BacktestReport(
    BacktestResult? Result, IReadOnlyList<string> Problems, IReadOnlyList<MissingSymbolHistory> Missing)
{
    /// <summary>The backtest ran.</summary>
    public static BacktestReport Done(BacktestResult result)
        => new(result, [], []);

    /// <summary>The request is wrong.</summary>
    public static BacktestReport Refused(IReadOnlyList<string> problems)
        => new(null, problems, []);

    /// <summary>The local history lacks some days.</summary>
    public static BacktestReport Lacking(IReadOnlyList<MissingSymbolHistory> missing)
        => new(null, [], missing);
}
