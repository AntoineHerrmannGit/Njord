using Njord.Domain.CorporateActions;
using static Njord.Domain.Tests.CorporateActions.CorporateActionSamples;

namespace Njord.Domain.Tests.CorporateActions;

public sealed class StockDividendTests
{
    [Fact]
    public void Stock_dividend_adds_new_shares_and_dilutes_past_prices()
    {
        var dividend = new StockDividend(Share, ExDate, Recorded, new ShareRatio(1, 20));

        Assert.True(dividend.IsCapitalChange);
        Assert.True(dividend.TryGetPriceFactor(default, out var factor));
        Assert.Equal(20m / 21m, factor);
        Assert.Equal([new ShareEntitlement(Share, Q(50m), ExDate)], dividend.EntitlementsFor(Q(1_000m)));
        Assert.Equal("Stock dividend 1:20 of #1842 on 2026-06-15", dividend.ToString());
    }
}
