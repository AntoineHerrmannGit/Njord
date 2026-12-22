using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.CorporateActions;

/// <summary>A dividend paid in new shares, e.g. one new share for 20 held.</summary>
public sealed record StockDividend : CorporateAction
{
    /// <summary>Creates a stock dividend.</summary>
    public StockDividend(InstrumentId instrument, DateOnly exDate, Timestamp recordedAt, ShareRatio ratio)
        : base(instrument, exDate, recordedAt)
        => Ratio = ratio;

    /// <summary>New shares received for shares held.</summary>
    public ShareRatio Ratio { get; }

    /// <inheritdoc />
    public override bool IsCapitalChange
        => true;

    /// <summary>Shares after the dividend over shares held, e.g. 21/20 for 1:20.</summary>
    public override decimal VolumeFactor
        => ((decimal)Ratio.Held + Ratio.Received) / Ratio.Held;

    /// <summary>Shares held over shares after the dividend, e.g. 20/21 for 1:20; needs no price.</summary>
    public override bool TryGetPriceFactor(AdjustmentPrices prices, out decimal factor)
    {
        factor = Ratio.Held / ((decimal)Ratio.Held + Ratio.Received);
        return true;
    }

    /// <summary>The new shares, added on the ex-date.</summary>
    public override IReadOnlyList<Entitlement> EntitlementsFor(Quantity held)
        => [new ShareEntitlement(Instrument, Ratio.Apply(held), ExDate)];

    /// <summary>Text such as <c>Stock dividend 1:20 of #1842 on 2026-06-15</c>.</summary>
    public override string ToString()
        => $"Stock dividend {Ratio} of {Instrument} on {ExDate:yyyy-MM-dd}";
}
