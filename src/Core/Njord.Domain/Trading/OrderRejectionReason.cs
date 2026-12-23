namespace Njord.Domain.Trading;

/// <summary>Why an order, or a change of an order, is refused.</summary>
public enum OrderRejectionReason
{
    /// <summary>Not refused.</summary>
    None = 0,

    /// <summary>The instrument is not among those of the session.</summary>
    UnknownInstrument = 1,

    /// <summary>The instrument expired or was delisted.</summary>
    InstrumentNoLongerTrades = 2,

    /// <summary>The quantity is not positive.</summary>
    QuantityNotPositive = 3,

    /// <summary>The quantity is not a whole number of lots.</summary>
    QuantityOffLot = 4,

    /// <summary>A price the type of the order needs is missing, or it has one it does not use.</summary>
    PricesDoNotFitType = 5,

    /// <summary>A price is not on the tick grid of the instrument.</summary>
    PriceOffTick = 6,

    /// <summary>A stop order waits for its price, so it cannot be immediate.</summary>
    StopCannotBeImmediate = 7,

    /// <summary>An immediate order was sent while the market is closed.</summary>
    MarketClosed = 8,

    /// <summary>There is no order with this identifier.</summary>
    UnknownOrder = 9,

    /// <summary>The order is already filled, cancelled, expired or rejected.</summary>
    OrderIsOver = 10,

    /// <summary>The new quantity is not above what is already filled.</summary>
    QuantityAlreadyFilled = 11,

    /// <summary>The stop price cannot change once the market reached it.</summary>
    StopAlreadyTriggered = 12,
}
