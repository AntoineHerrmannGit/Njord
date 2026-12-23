namespace Njord.Portfolio.Derivatives;

/// <summary>What ended a position on a derivative, other than an order.</summary>
public enum DerivativeEventKind
{
    /// <summary>An option was worth nothing at its expiry.</summary>
    ExpiredWorthless = 1,

    /// <summary>The value of the contract was paid in cash at its expiry.</summary>
    SettledInCash = 2,

    /// <summary>The holder used the option, and the underlying was delivered.</summary>
    Exercised = 3,

    /// <summary>The option sold was used by its holder, and the underlying was delivered.</summary>
    Assigned = 4,

    /// <summary>A future to be delivered was closed at its last price: Njord never takes delivery of a commodity.</summary>
    ClosedBeforeDelivery = 5,

    /// <summary>
    /// The capital of the underlying changed: the option became another contract, and was closed at its last price.
    /// </summary>
    ClosedByAdjustment = 6,
}
