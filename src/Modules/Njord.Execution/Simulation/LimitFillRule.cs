namespace Njord.Execution.Simulation;

/// <summary>When a limit order that waits is filled by a bar or a trade.</summary>
public enum LimitFillRule
{
    /// <summary>
    /// When the market trades beyond the limit price, by one tick at least. Prudent: at the limit price itself, others
    /// may have been ahead in the queue.
    /// </summary>
    TradedThrough = 1,

    /// <summary>As soon as the market trades at the limit price. Optimistic.</summary>
    Touched = 2,
}
