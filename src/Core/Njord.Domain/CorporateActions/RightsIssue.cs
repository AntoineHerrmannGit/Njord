using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.CorporateActions;

/// <summary>
/// A rights issue: holders receive one right per share held, tradable as its own instrument, entitling them to subscribe
/// new shares at a discount, e.g. one new share for five rights at 8.00. The price of the share drops to the theoretical
/// ex-rights price on the ex-date.
/// </summary>
public sealed record RightsIssue : CorporateAction
{
    /// <summary>Creates a rights issue.</summary>
    /// <exception cref="ArgumentException">
    /// The rights instrument is not assigned or is the share itself, or the subscription price is not strictly positive.
    /// </exception>
    public RightsIssue(
        InstrumentId instrument,
        DateOnly exDate,
        Timestamp recordedAt,
        InstrumentId rights,
        ShareRatio subscription,
        Price subscriptionPrice)
        : base(instrument, exDate, recordedAt)
    {
        Rights = Guard.Assigned(rights);
        if (rights == instrument)
        {
            throw new ArgumentException("The rights are an instrument of their own.", nameof(rights));
        }

        if (!subscriptionPrice.IsDefined || subscriptionPrice <= Price.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(subscriptionPrice), subscriptionPrice, "The subscription price must be positive.");
        }

        Subscription = subscription;
        SubscriptionPrice = subscriptionPrice;
    }

    /// <summary>The instrument of the rights, one received per share held.</summary>
    public InstrumentId Rights { get; }

    /// <summary>New shares that can be subscribed for rights held.</summary>
    public ShareRatio Subscription { get; }

    /// <summary>Price paid per new share.</summary>
    public Price SubscriptionPrice { get; }

    /// <inheritdoc />
    public override bool IsCapitalChange
        => true;

    /// <summary>
    /// Theoretical ex-rights price over the close: (held × close + new × subscription price) / (held + new) / close.
    /// </summary>
    public override bool TryGetPriceFactor(AdjustmentPrices prices, out decimal factor)
    {
        factor = 1m;
        var close = prices.CloseBeforeExDate;
        if (!close.IsDefined || close <= Price.Zero)
        {
            return false;
        }

        var closeValue = close.ToDecimal();
        var sharesAfter = Subscription.Held + Subscription.Received;
        var theoreticalPrice = ((Subscription.Held * closeValue) + (Subscription.Received * SubscriptionPrice.ToDecimal())) / sharesAfter;
        factor = theoreticalPrice / closeValue;
        return true;
    }

    /// <summary>One right per share held, added on the ex-date; subscribing is a decision of the holder, not an entitlement.</summary>
    public override IReadOnlyList<Entitlement> EntitlementsFor(Quantity held)
        => [new ShareEntitlement(Rights, held, ExDate)];

    /// <summary>Text such as <c>Rights issue 1:5 at 8 of #1842 on 2026-06-15</c>.</summary>
    public override string ToString()
        => $"Rights issue {Subscription} at {SubscriptionPrice} of {Instrument} on {ExDate:yyyy-MM-dd}";
}
