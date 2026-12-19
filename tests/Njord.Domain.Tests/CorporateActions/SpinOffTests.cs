using Njord.Domain.CorporateActions;
using static Njord.Domain.Tests.CorporateActions.CorporateActionSamples;

namespace Njord.Domain.Tests.CorporateActions;

public sealed class SpinOffTests
{
    private readonly SpinOff _spinOff = new(Share, ExDate, Recorded, NewCompany, new ShareRatio(1, 3));

    [Fact]
    public void Holders_receive_shares_of_the_new_company()
    {
        Assert.True(_spinOff.IsCapitalChange);
        Assert.Equal([new ShareEntitlement(NewCompany, Q(100m), ExDate)], _spinOff.EntitlementsFor(Q(300m)));
    }

    [Fact]
    public void Price_factor_detaches_the_value_received()
    {
        // One new share at 30 for three held: 10 detached from a close of 100.
        Assert.True(_spinOff.TryGetPriceFactor(new AdjustmentPrices(P(100m), P(30m)), out var factor));

        Assert.Equal(0.9m, factor);
        Assert.False(_spinOff.TryGetPriceFactor(AdjustmentPrices.FromClose(P(100m)), out _));
    }

    [Fact]
    public void Spin_off_delivers_another_instrument()
    {
        Assert.Throws<ArgumentException>(() => new SpinOff(Share, ExDate, Recorded, Share, new ShareRatio(1, 3)));
        Assert.Equal("Spin-off 1:3 of #2001 from #1842 on 2026-06-15", _spinOff.ToString());
    }
}
