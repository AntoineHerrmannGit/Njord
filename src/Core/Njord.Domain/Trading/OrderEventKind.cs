namespace Njord.Domain.Trading;

/// <summary>What happened to an order.</summary>
public enum OrderEventKind
{
    /// <summary>The order was sent.</summary>
    Submitted = 1,

    /// <summary>The order was refused.</summary>
    Rejected = 2,

    /// <summary>The venue took the order.</summary>
    Accepted = 3,

    /// <summary>The market reached the stop price: the order can now be filled.</summary>
    Triggered = 4,

    /// <summary>The order was filled, in full or in part.</summary>
    Filled = 5,

    /// <summary>The quantity or a price of the order changed.</summary>
    Amended = 6,

    /// <summary>What was left of the order was cancelled.</summary>
    Cancelled = 7,

    /// <summary>What was left of the order ended with its validity.</summary>
    Expired = 8,
}
