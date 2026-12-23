using System.Globalization;

namespace Njord.Contracts.Backtests;

/// <summary>
/// The topics of the backtests (docs/04-protocole-bus.md §13): the commands go to <see cref="Run"/> and
/// <see cref="Stop"/>, the events of a backtest to <c>backtest.run.&lt;id&gt;.started</c>, <c>.progress</c> and
/// <c>.finished</c>.
/// </summary>
public static class BacktestTopics
{
    /// <summary>The topic of <see cref="RunBacktest"/>, handled by the Host.</summary>
    public const string Run = "backtest.run";

    /// <summary>The topic of <see cref="StopBacktest"/>, handled by the Host.</summary>
    public const string Stop = "backtest.stop";

    /// <summary>The pattern of the events of every backtest, e.g. for a screen that follows them all.</summary>
    public const string EveryBacktest = "backtest.run.*.*";

    /// <summary>The topic of the <see cref="BacktestStarted"/> of a backtest.</summary>
    public static string Started(Guid backtestId)
        => $"{Of(backtestId)}.started";

    /// <summary>The topic of the <see cref="BacktestProgressed"/> of a backtest.</summary>
    public static string Progress(Guid backtestId)
        => $"{Of(backtestId)}.progress";

    /// <summary>The topic of the <see cref="BacktestFinished"/> of a backtest.</summary>
    public static string Finished(Guid backtestId)
        => $"{Of(backtestId)}.finished";

    /// <summary>The pattern of every event of a backtest.</summary>
    public static string EventsOf(Guid backtestId)
        => $"{Of(backtestId)}.*";

    private static string Of(Guid backtestId)
        => string.Create(CultureInfo.InvariantCulture, $"{Run}.{backtestId:N}");
}
