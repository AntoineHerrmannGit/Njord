namespace Njord.Domain.Trading;

/// <summary>Where an order stands in its life.</summary>
public enum OrderStatus
{
    /// <summary>Sent, not accepted by the venue yet.</summary>
    Submitted = 1,

    /// <summary>Accepted by the venue: waiting for its stop or for a fill, perhaps filled in part.</summary>
    Working = 2,

    /// <summary>Filled in full.</summary>
    Filled = 3,

    /// <summary>Cancelled; it may have been filled in part before.</summary>
    Cancelled = 4,

    /// <summary>Ended with its validity; it may have been filled in part before.</summary>
    Expired = 5,

    /// <summary>Refused: it never traded.</summary>
    Rejected = 6,
}
