using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Business.Tests.CorporateActions;

/// <summary>
/// Corporate actions change the shares of an issuer or pay its holders. A backtest trades raw prices: share entitlements
/// change the position at the opening of the ex-date, when the price drops, and cash is credited on the payment date.
/// Research series are adjusted backwards by multiplicative factors, for capital changes only or for a total return.
/// Actions are bitemporal, like the instruments: a correction is seen only with knowledge after it.
/// </summary>
public sealed class CorporateActionTests
{
    private static readonly InstrumentId _share = new(1);
    private static readonly InstrumentId _newCompany = new(2);
    private static readonly InstrumentId _rights = new(3);
    private static readonly Currency _usd = new("USD");
    private static readonly DateOnly _exDate = new(2026, 6, 15);
    private static readonly DateOnly _eve = new(2026, 6, 12);
    private static readonly DateOnly _paymentDate = new(2026, 6, 30);
    private static readonly Timestamp _announced = Timestamp.FromDateTime(new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Split_keeps_the_value_of_a_position_continuous()
    {
        // Given 100 shares closing at 400 on the eve of a 4:1 split, opening at 100 on the ex-date
        var split = new Split(_share, _exDate, _announced, new ShareRatio(4, 1));
        var held = Q(100m);

        // When the entitlement is applied at the opening of the ex-date
        var entitlement = Assert.IsType<ShareEntitlement>(Assert.Single(split.EntitlementsFor(held)));
        var after = held + entitlement.Quantity;

        // Then the position holds 400 shares, worth 40 000 before and after
        Assert.Equal(_exDate, entitlement.Date);
        Assert.Equal(Q(400m), after);
        Assert.Equal(Exposure.Of(P(400m), held, Multiplier.One), Exposure.Of(P(100m), after, Multiplier.One));
    }

    [Fact]
    public void Dividend_cash_arrives_on_the_payment_date_not_the_ex_date()
    {
        // Given 500 shares held on the eve of a 0.80 dollar dividend
        var dividend = new CashDividend(_share, _exDate, _announced, new Money(0.80m, _usd), _paymentDate);

        // When the entitlements of the position are computed
        var cash = Assert.IsType<CashEntitlement>(Assert.Single(dividend.EntitlementsFor(Q(500m))));

        // Then 400 dollars are credited on the payment date
        Assert.Equal(new Money(400m, _usd), cash.Amount);
        Assert.Equal(_paymentDate, cash.Date);
    }

    [Fact]
    public void Short_position_owes_the_dividend()
    {
        // Given a short position of 500 shares on the eve of a 0.80 dollar dividend
        var dividend = new CashDividend(_share, _exDate, _announced, new Money(0.80m, _usd), _paymentDate);

        // When the entitlements are computed
        var cash = Assert.IsType<CashEntitlement>(Assert.Single(dividend.EntitlementsFor(Q(-500m))));

        // Then the position pays 400 dollars
        Assert.Equal(new Money(-400m, _usd), cash.Amount);
    }

    [Fact]
    public void Research_series_are_adjusted_for_capital_changes_or_total_return()
    {
        // Given a 2:1 split in March, and a 1 dollar dividend in June detached from a close of 50
        var splitDate = new DateOnly(2026, 3, 2);
        CorporateAction[] actions =
        [
            new Split(_share, splitDate, _announced, new ShareRatio(2, 1)),
            new CashDividend(_share, _exDate, _announced, new Money(1m, _usd), _paymentDate),
        ];

        // When a price of 100 from February is adjusted
        var capital = PriceAdjustmentSchedule.Build(actions, PriceAdjustment.Capital, _ => AdjustmentPrices.FromClose(P(50m)), out _);
        var totalReturn = PriceAdjustmentSchedule.Build(
            actions, PriceAdjustment.TotalReturn, _ => AdjustmentPrices.FromClose(P(50m)), out _);
        var february = new DateOnly(2026, 2, 2);

        // Then it reads 50 split-adjusted, and 49 in the total-return series; recent prices are unchanged
        Assert.Equal(P(50m), capital.Adjust(P(100m), february));
        Assert.Equal(P(49m), totalReturn.Adjust(P(100m), february));
        Assert.Equal(P(48m), totalReturn.Adjust(P(48m), _exDate));
    }

    [Fact]
    public void Spin_off_delivers_new_shares_and_detaches_their_value()
    {
        // Given 300 shares closing at 100, and a spin-off of one new share for three, first traded at 30
        var spinOff = new SpinOff(_share, _exDate, _announced, _newCompany, new ShareRatio(1, 3));

        // When the entitlement and the price factor are computed
        var received = Assert.IsType<ShareEntitlement>(Assert.Single(spinOff.EntitlementsFor(Q(300m))));
        Assert.True(spinOff.TryGetPriceFactor(new AdjustmentPrices(P(100m), P(30m)), out var factor));

        // Then the holder receives 100 shares of the new company, and past parent prices lose 10 %
        Assert.Equal(new ShareEntitlement(_newCompany, Q(100m), _exDate), received);
        Assert.Equal(0.9m, factor);
    }

    [Fact]
    public void Rights_issue_gives_tradable_rights_and_a_theoretical_ex_rights_price()
    {
        // Given 400 shares closing at 10, and a rights issue of one new share for four at 5
        var issue = new RightsIssue(_share, _exDate, _announced, _rights, new ShareRatio(1, 4), P(5m));

        // When the entitlement and the price factor are computed
        var rights = Assert.IsType<ShareEntitlement>(Assert.Single(issue.EntitlementsFor(Q(400m))));
        Assert.True(issue.TryGetPriceFactor(AdjustmentPrices.FromClose(P(10m)), out var factor));

        // Then the holder receives 400 rights, and the theoretical ex-rights price is 9
        Assert.Equal(new ShareEntitlement(_rights, Q(400m), _exDate), rights);
        Assert.Equal(P(9m), Price.FromDecimal(10m * factor));
    }

    [Fact]
    public void Corrected_dividend_is_replayed_as_known_at_the_time()
    {
        // Given a dividend announced at 0.80 on 1 May, corrected to 0.85 on 20 May
        var corrected = Timestamp.FromDateTime(new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc));
        var history = CorporateActionHistory.Empty
            .Record(new CashDividend(_share, _exDate, _announced, new Money(0.80m, _usd), _paymentDate))
            .Record(new CashDividend(_share, _exDate, corrected, new Money(0.85m, _usd), _paymentDate));

        // When a backtest is replayed as known on 10 May, and with today's knowledge
        var asKnownThen = history.ActionsOn(_share, Timestamp.FromDateTime(new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc)));
        var latest = history.ActionsOn(_share, Timestamp.MaxValue);

        // Then the replay uses 0.80, and today's view 0.85
        Assert.Equal(new Money(0.80m, _usd), Assert.IsType<CashDividend>(Assert.Single(asKnownThen)).AmountPerShare);
        Assert.Equal(new Money(0.85m, _usd), Assert.IsType<CashDividend>(Assert.Single(latest)).AmountPerShare);
    }

    [Fact]
    public void Missing_close_is_reported_instead_of_a_wrong_adjustment()
    {
        // Given a dividend whose close on the eve of the ex-date is missing from the market data
        var dividend = new CashDividend(_share, _exDate, _announced, new Money(1m, _usd), _paymentDate);

        // When a total-return series is built
        var schedule = PriceAdjustmentSchedule.Build(
            [dividend], PriceAdjustment.TotalReturn, _ => AdjustmentPrices.FromClose(Price.Undefined), out var skipped);

        // Then the dividend is left out and reported, and prices are not adjusted for it
        Assert.Equal([dividend], skipped);
        Assert.Equal(P(100m), schedule.Adjust(P(100m), _eve));
    }

    private static Price P(decimal value)
        => Price.FromDecimal(value);

    private static Quantity Q(decimal value)
        => Quantity.FromDecimal(value);
}
