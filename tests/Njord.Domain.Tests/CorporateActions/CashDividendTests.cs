using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using static Njord.Domain.Tests.CorporateActions.CorporateActionSamples;

namespace Njord.Domain.Tests.CorporateActions;

public sealed class CashDividendTests
{
    private readonly CashDividend _dividend = new(Share, ExDate, Recorded, Dollars(2m), PaymentDate);

    [Fact]
    public void Dividend_is_paid_on_the_payment_date_for_the_shares_held()
    {
        Assert.False(_dividend.IsCapitalChange);
        Assert.Equal([new CashEntitlement(Dollars(200m), PaymentDate)], _dividend.EntitlementsFor(Q(100m)));
        Assert.Equal([new CashEntitlement(Dollars(-200m), PaymentDate)], _dividend.EntitlementsFor(Q(-100m)));
    }

    [Fact]
    public void Price_factor_detaches_the_dividend_from_the_close()
    {
        Assert.True(_dividend.TryGetPriceFactor(AdjustmentPrices.FromClose(P(100m)), out var factor));

        Assert.Equal(0.98m, factor);
    }

    [Fact]
    public void Price_factor_needs_a_close_above_the_dividend()
    {
        Assert.False(_dividend.TryGetPriceFactor(AdjustmentPrices.FromClose(P(2m)), out _));
        Assert.False(_dividend.TryGetPriceFactor(AdjustmentPrices.FromClose(Price.Undefined), out _));
        Assert.False(_dividend.TryGetPriceFactor(AdjustmentPrices.FromClose(P(0m)), out _));
    }

    [Fact]
    public void Invalid_dividends_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CashDividend(Share, ExDate, Recorded, Dollars(0m), PaymentDate));
        Assert.Throws<ArgumentException>(() => new CashDividend(Share, ExDate, Recorded, Dollars(1m), ExDate.AddDays(-1)));
        Assert.Throws<ArgumentException>(() => new CashDividend(InstrumentId.None, ExDate, Recorded, Dollars(1m), PaymentDate));
    }

    [Fact]
    public void Dividend_text_names_amount_and_date()
        => Assert.Equal("Dividend 2 USD of #1842 on 2026-06-15", _dividend.ToString());
}
