using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.CorporateActions;

/// <summary>
/// A spin-off: holders receive shares of a new company, e.g. one share of the new company for three held. The value of
/// the shares received is detached from the price of the parent on the ex-date.
/// </summary>
public sealed record SpinOff : CorporateAction
{
    /// <summary>Creates a spin-off.</summary>
    /// <exception cref="ArgumentException">The instrument received is not assigned or is the parent itself.</exception>
    public SpinOff(InstrumentId instrument, DateOnly exDate, Timestamp recordedAt, InstrumentId received, ShareRatio ratio)
        : base(instrument, exDate, recordedAt)
    {
        Received = Guard.Assigned(received);
        if (received == instrument)
        {
            throw new ArgumentException("A spin-off delivers shares of another instrument.", nameof(received));
        }

        Ratio = ratio;
    }

    /// <summary>The instrument of the new company.</summary>
    public InstrumentId Received { get; }

    /// <summary>Shares of the new company for shares of the parent held.</summary>
    public ShareRatio Ratio { get; }

    /// <inheritdoc />
    public override bool IsCapitalChange
        => true;

    /// <summary>(close − ratio × price of the new share) / close; needs the first price of the new share.</summary>
    public override bool TryGetPriceFactor(AdjustmentPrices prices, out decimal factor)
    {
        factor = 1m;
        var receivedPrice = prices.ReceivedInstrumentPrice;
        if (!receivedPrice.IsDefined || receivedPrice <= Price.Zero)
        {
            return false;
        }

        return TryGetDetachmentFactor(prices.CloseBeforeExDate, Ratio.Value * receivedPrice.ToDecimal(), out factor);
    }

    /// <summary>Shares of the new company, added on the ex-date; the parent position is unchanged.</summary>
    public override IReadOnlyList<Entitlement> EntitlementsFor(Quantity held)
        => [new ShareEntitlement(Received, Ratio.Apply(held), ExDate)];

    /// <summary>Text such as <c>Spin-off 1:3 of #2001 from #1842 on 2026-06-15</c>.</summary>
    public override string ToString()
        => $"Spin-off {Ratio} of {Received} from {Instrument} on {ExDate:yyyy-MM-dd}";
}
