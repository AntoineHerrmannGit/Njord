using Njord.Domain.CorporateActions;
using Njord.Domain.Numerics;
using static Njord.Domain.Tests.CorporateActions.CorporateActionSamples;

namespace Njord.Domain.Tests.CorporateActions;

public sealed class RightsIssueTests
{
    private readonly RightsIssue _issue = new(Share, ExDate, Recorded, Rights, new ShareRatio(1, 4), P(5m));

    [Fact]
    public void Holders_receive_one_right_per_share()
    {
        Assert.True(_issue.IsCapitalChange);
        Assert.Equal([new ShareEntitlement(Rights, Q(400m), ExDate)], _issue.EntitlementsFor(Q(400m)));
    }

    [Fact]
    public void Price_factor_is_the_theoretical_ex_rights_price_over_the_close()
    {
        // (4 × 10 + 1 × 5) / 5 = 9, over a close of 10.
        Assert.True(_issue.TryGetPriceFactor(AdjustmentPrices.FromClose(P(10m)), out var factor));

        Assert.Equal(0.9m, factor);
        Assert.False(_issue.TryGetPriceFactor(AdjustmentPrices.FromClose(Price.Undefined), out _));
    }

    [Fact]
    public void Invalid_rights_issues_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new RightsIssue(Share, ExDate, Recorded, Share, new ShareRatio(1, 4), P(5m)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RightsIssue(Share, ExDate, Recorded, Rights, new ShareRatio(1, 4), P(0m)));
        Assert.Equal("Rights issue 1:4 at 5 of #1842 on 2026-06-15", _issue.ToString());
    }
}
