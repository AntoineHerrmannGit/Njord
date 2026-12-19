using Njord.Domain.CorporateActions;
using static Njord.Domain.Tests.CorporateActions.CorporateActionSamples;

namespace Njord.Domain.Tests.CorporateActions;

public sealed class SplitTests
{
    [Fact]
    public void Split_multiplies_shares_on_the_ex_date_and_divides_past_prices()
    {
        var split = new Split(Share, ExDate, Recorded, new ShareRatio(4, 1));

        Assert.True(split.IsCapitalChange);
        Assert.True(split.TryGetPriceFactor(default, out var factor));
        Assert.Equal(0.25m, factor);
        Assert.Equal([new ShareEntitlement(Share, Q(300m), ExDate)], split.EntitlementsFor(Q(100m)));
    }

    [Fact]
    public void Reverse_split_removes_shares()
    {
        var reverse = new Split(Share, ExDate, Recorded, new ShareRatio(1, 10));

        Assert.True(reverse.TryGetPriceFactor(default, out var factor));
        Assert.Equal(10m, factor);
        Assert.Equal([new ShareEntitlement(Share, Q(-900m), ExDate)], reverse.EntitlementsFor(Q(1_000m)));
    }

    [Fact]
    public void Split_must_change_the_number_of_shares()
        => Assert.Throws<ArgumentException>(() => new Split(Share, ExDate, Recorded, new ShareRatio(2, 2)));

    [Fact]
    public void Split_text_names_ratio_and_date()
        => Assert.Equal("Split 4:1 of #1842 on 2026-06-15", new Split(Share, ExDate, Recorded, new ShareRatio(4, 1)).ToString());
}
