using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.CorporateActions;

/// <summary>A split (4:1: four shares for one) or a reverse split (1:10: one share for ten).</summary>
public sealed record Split : CorporateAction
{
    /// <summary>Creates a split.</summary>
    /// <exception cref="ArgumentException">The ratio is 1:1, which changes nothing.</exception>
    public Split(InstrumentId instrument, DateOnly exDate, Timestamp recordedAt, ShareRatio ratio)
        : base(instrument, exDate, recordedAt)
    {
        if (ratio.Received == ratio.Held)
        {
            throw new ArgumentException($"A split changes the number of shares ({ratio}).", nameof(ratio));
        }

        Ratio = ratio;
    }

    /// <summary>Shares after the split for shares before it.</summary>
    public ShareRatio Ratio { get; }

    /// <inheritdoc />
    public override bool IsCapitalChange
        => true;

    /// <summary>The ratio, e.g. 4 for 4:1.</summary>
    public override decimal VolumeFactor
        => (decimal)Ratio.Received / Ratio.Held;

    /// <summary>The inverse of the ratio, e.g. 0.25 for 4:1; needs no price.</summary>
    public override bool TryGetPriceFactor(AdjustmentPrices prices, out decimal factor)
    {
        factor = (decimal)Ratio.Held / Ratio.Received;
        return true;
    }

    /// <summary>The change in the number of shares on the ex-date, e.g. +300 for 100 shares split 4:1.</summary>
    public override IReadOnlyList<Entitlement> EntitlementsFor(Quantity held)
        => [new ShareEntitlement(Instrument, Ratio.Apply(held) - held, ExDate)];

    /// <summary>Text such as <c>Split 4:1 of #1842 on 2026-06-15</c>.</summary>
    public override string ToString()
        => $"Split {Ratio} of {Instrument} on {ExDate:yyyy-MM-dd}";
}
