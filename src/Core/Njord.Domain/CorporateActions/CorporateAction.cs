using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.CorporateActions;

/// <summary>
/// An event decided by an issuer that changes its shares or pays its holders: split, dividend, spin-off, rights issue.
/// It takes effect at the opening of its ex-date: the price drops, positions held the evening before are entitled. Like
/// instrument versions, an action is bitemporal: it is known from <see cref="RecordedAt"/>, and a correction is the same
/// action (same kind, instrument and ex-date) recorded later.
/// </summary>
public abstract record CorporateAction
{
    /// <summary>Creates an action.</summary>
    /// <exception cref="ArgumentException"><paramref name="instrument"/> is not assigned.</exception>
    protected CorporateAction(InstrumentId instrument, DateOnly exDate, Timestamp recordedAt)
    {
        Instrument = Guard.Assigned(instrument);
        ExDate = exDate;
        RecordedAt = recordedAt;
    }

    /// <summary>The instrument whose holders are concerned.</summary>
    public InstrumentId Instrument { get; }

    /// <summary>First trading day without the entitlement: the price is adjusted from its opening.</summary>
    public DateOnly ExDate { get; }

    /// <summary>When Njord recorded the action (knowledge time).</summary>
    public Timestamp RecordedAt { get; }

    /// <summary>
    /// True for a change of capital, adjusted in <see cref="PriceAdjustment.Capital"/> series; false for a cash
    /// distribution.
    /// </summary>
    public abstract bool IsCapitalChange { get; }

    /// <summary>
    /// The factor applied to prices before the ex-date, so that they compare with prices after it; false when the
    /// prices given do not allow it (undefined, not positive, or a dividend not lower than the close).
    /// </summary>
    public abstract bool TryGetPriceFactor(AdjustmentPrices prices, out decimal factor);

    /// <summary>What a position of <paramref name="held"/> shares the evening before the ex-date receives, or owes when short.</summary>
    public abstract IReadOnlyList<Entitlement> EntitlementsFor(Quantity held);

    /// <summary>True when the two records describe the same action, e.g. a dividend and its correction.</summary>
    public bool IsSameActionAs(CorporateAction other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return GetType() == other.GetType() && Instrument == other.Instrument && ExDate == other.ExDate;
    }

    /// <summary>The factor (close − value detached) / close, when both are known and the result is positive.</summary>
    protected static bool TryGetDetachmentFactor(Price close, decimal detachedValue, out decimal factor)
    {
        factor = 1m;
        if (!close.IsDefined || close <= Price.Zero)
        {
            return false;
        }

        var closeValue = close.ToDecimal();
        if (detachedValue < 0m || detachedValue >= closeValue)
        {
            return false;
        }

        factor = (closeValue - detachedValue) / closeValue;
        return true;
    }
}
