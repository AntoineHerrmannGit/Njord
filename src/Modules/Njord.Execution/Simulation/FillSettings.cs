namespace Njord.Execution.Simulation;

/// <summary>Settings of <see cref="StandardFillModel"/>; prudent by default.</summary>
public sealed record FillSettings
{
    /// <summary>When a waiting limit order is filled by a bar or a trade.</summary>
    public LimitFillRule LimitRule { get; init; } = LimitFillRule.TradedThrough;

    /// <summary>
    /// Ticks lost by an order that takes the price of a bar or of a trade, which do not show the spread. Never applied
    /// to quotes, whose spread is paid for real, nor to a waiting limit order.
    /// </summary>
    public int SlippageTicks { get; init; } = 1;

    /// <summary>Fraction of the price lost in addition to the ticks, e.g. 0.0002 for 2 basis points.</summary>
    public decimal SlippageRate { get; init; }

    /// <summary>
    /// Largest share of the quantity of a bar, a trade or a quote that the orders of one side can take, e.g. 0.1; what
    /// is left waits for the next data. Null for no limit.
    /// </summary>
    public decimal? MaxVolumeShare { get; init; }
}
