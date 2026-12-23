namespace Njord.Backtest.Results;

/// <summary>Measures of the round trips, in the base currency; those without exchange rate are left out.</summary>
public sealed record TradeStatistics
{
    /// <summary>Number of round trips.</summary>
    public required int Count { get; init; }

    /// <summary>Share of them that made a profit; null without any.</summary>
    public double? WinningShare { get; init; }

    /// <summary>Average profit of the winning ones; null without any.</summary>
    public decimal? AverageWin { get; init; }

    /// <summary>Average loss of the losing ones, negative; null without any.</summary>
    public decimal? AverageLoss { get; init; }

    /// <summary>Best profit; null without any.</summary>
    public decimal? Best { get; init; }

    /// <summary>Worst profit; null without any.</summary>
    public decimal? Worst { get; init; }

    /// <summary>Sum of the gains over the sum of the losses; null without any loss.</summary>
    public double? ProfitFactor { get; init; }

    /// <summary>Average time a position was held, in days; null without any.</summary>
    public double? AverageDays { get; init; }
}
