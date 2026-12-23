namespace Njord.Execution.Simulation;

/// <summary>
/// When, inside a bar, an order would be filled. A bar does not tell which of its high and low came first: orders are
/// taken in this order, the unfavourable one first (architecture §5.1).
/// </summary>
public enum FillMoment
{
    /// <summary>At the first price: nothing can come before.</summary>
    Open = 1,

    /// <summary>When the market reaches a stop price, supposed to happen before any limit price is reached.</summary>
    Stop = 2,

    /// <summary>When the market reaches a limit price.</summary>
    Limit = 3,
}
