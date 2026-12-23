namespace Njord.Domain.Trading;

/// <summary>At which price an order may trade, and from when (TRD-05).</summary>
public enum OrderType
{
    /// <summary>At any price, at once.</summary>
    Market = 1,

    /// <summary>At the limit price or better.</summary>
    Limit = 2,

    /// <summary>A market order that starts when the market reaches the stop price: up for a buy, down for a sale.</summary>
    Stop = 3,

    /// <summary>A limit order that starts when the market reaches the stop price: up for a buy, down for a sale.</summary>
    StopLimit = 4,
}
