using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Conventions;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using static Njord.Domain.Tests.Instruments.InstrumentSamples;

namespace Njord.Domain.Tests.Instruments;

public sealed class InstrumentTests
{
    [Fact]
    public void Instrument_exposes_its_definition_and_derives_its_asset_class()
    {
        var apple = Share();

        Assert.Equal(Id, apple.Id);
        Assert.Equal(AssetClass.Equity, apple.AssetClass);
        Assert.Equal(QuoteConvention.Price, apple.Quotation);
        Assert.True(apple.IsTradable);
        Assert.Equal("#1842 Apple Inc. common stock (XNAS, USD)", apple.ToString());
    }

    [Fact]
    public void Instrument_without_trading_rules_is_not_tradable()
    {
        var researchOnly = new Instrument(
            Id, "Apple Inc. common stock", Nasdaq, Usd, QuoteConvention.Price, Listing, null, new EquityTerms(EquityKind.CommonStock));

        Assert.False(researchOnly.IsTradable);
    }

    [Fact]
    public void Instrument_is_listed_within_its_listing_period()
    {
        var apple = Share();

        Assert.False(apple.IsListedAt(new Timestamp(999)));
        Assert.True(apple.IsListedAt(new Timestamp(1_000)));
    }

    [Fact]
    public void Instruments_with_the_same_definition_are_equal()
    {
        Assert.Equal(Share(), Share());
        var finerTick = new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.0001m))), Quantity.FromDecimal(1m), 1m);

        Assert.NotEqual(Share(), Share(finerTick));
    }

    [Fact]
    public void Invalid_common_fields_are_rejected()
    {
        var terms = new EquityTerms(EquityKind.CommonStock);

        Assert.Throws<ArgumentException>(
            () => new Instrument(InstrumentId.None, "Apple", Nasdaq, Usd, QuoteConvention.Price, Listing, null, terms));
        Assert.Throws<ArgumentException>(() => new Instrument(Id, " ", Nasdaq, Usd, QuoteConvention.Price, Listing, null, terms));
        Assert.Throws<ArgumentException>(() => new Instrument(Id, "Apple", Venue.None, Usd, QuoteConvention.Price, Listing, null, terms));
        Assert.Throws<ArgumentException>(
            () => new Instrument(Id, "Apple", Nasdaq, Currency.None, QuoteConvention.Price, Listing, null, terms));
        Assert.Throws<ArgumentException>(() => new Instrument(Id, "Apple", Nasdaq, Usd, QuoteConvention.None, Listing, null, terms));
        Assert.Throws<ArgumentNullException>(() => new Instrument(Id, "Apple", Nasdaq, Usd, QuoteConvention.Price, Listing, null, null!));
    }

    [Fact]
    public void Index_with_trading_rules_is_rejected()
    {
        var terms = new IndexTerms(IndexReturnType.PriceReturn);

        Assert.Throws<ArgumentException>(
            () => new Instrument(Id, "S&P 500", Nasdaq, Usd, QuoteConvention.Price, Listing, ShareRules, terms));
        Assert.False(new Instrument(Id, "S&P 500", Nasdaq, Usd, QuoteConvention.Price, Listing, null, terms).IsTradable);
    }

    [Fact]
    public void Derivative_cannot_be_its_own_underlying()
    {
        var option = new OptionTerms(
            Id, OptionRight.Call, Price.FromDecimal(100m), ExerciseStyle.American, new DateOnly(2027, 3, 19), SettlementMethod.Physical);
        var future = new FutureTerms("ES", new ContractMonth(2027, 3), new DateOnly(2027, 3, 19), SettlementMethod.Cash, Id);

        Assert.Throws<ArgumentException>(
            () => new Instrument(Id, "Option", Nasdaq, Usd, QuoteConvention.Price, Listing, ShareRules, option));
        Assert.Throws<ArgumentException>(
            () => new Instrument(Id, "Future", Nasdaq, Usd, QuoteConvention.Price, Listing, ShareRules, future));
    }

    [Fact]
    public void Fx_pair_is_quoted_in_its_quote_currency()
    {
        var eurUsd = new FxTerms(Eur, Usd);

        Assert.Equal(
            AssetClass.Fx, new Instrument(Id, "EUR/USD", OverTheCounter, Usd, QuoteConvention.Price, Listing, null, eurUsd).AssetClass);
        Assert.Throws<ArgumentException>(
            () => new Instrument(Id, "EUR/USD", OverTheCounter, Eur, QuoteConvention.Price, Listing, null, eurUsd));
    }

    [Fact]
    public void Bond_quoted_in_percent_of_par_has_a_multiplier_of_face_value_over_100()
    {
        var bond = new BondTerms(
            new DateOnly(2020, 5, 25), new DateOnly(2030, 5, 25), 1_000m, new FixedCoupon(0.025m, CouponFrequency.Annual),
            DayCountConvention.ActActIcma, BusinessDayConvention.Following, 2, RedemptionType.Bullet);
        var rules = new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.001m))), Quantity.FromDecimal(1m), 10m);
        var wrongRules = new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.001m))), Quantity.FromDecimal(1m), 1m);

        Assert.Equal(
            AssetClass.Bond, new Instrument(Id, "OAT", OverTheCounter, Eur, QuoteConvention.PercentOfPar, Listing, rules, bond).AssetClass);
        Assert.Throws<ArgumentException>(
            () => new Instrument(Id, "OAT", OverTheCounter, Eur, QuoteConvention.PercentOfPar, Listing, wrongRules, bond));
        Assert.True(new Instrument(Id, "OAT", OverTheCounter, Eur, QuoteConvention.YieldPercent, Listing, wrongRules, bond).IsTradable);
    }

    [Fact]
    public void Repo_cannot_be_its_own_collateral()
    {
        var repo = new RepoTerms(Tenor.Overnight, new SpecificCollateral(Id), RepoType.Classic, DayCountConvention.Act360, 0);

        Assert.Throws<ArgumentException>(
            () => new Instrument(Id, "Repo", OverTheCounter, Eur, QuoteConvention.RatePercent, Listing, null, repo));
    }

    [Fact]
    public void Swap_and_swaption_are_quoted_in_a_currency_of_their_legs()
    {
        var swap = TenYearEurSwap();
        var swaption = new SwaptionTerms(
            new Tenor(1, TenorUnit.Year), swap, SwaptionType.Payer, ExerciseStyle.European, SwaptionSettlement.Physical);

        Assert.Equal(
            AssetClass.Swap,
            new Instrument(Id, "EUR 10Y", OverTheCounter, Eur, QuoteConvention.RatePercent, Listing, null, swap).AssetClass);
        Assert.Throws<ArgumentException>(
            () => new Instrument(Id, "EUR 10Y", OverTheCounter, Usd, QuoteConvention.RatePercent, Listing, null, swap));
        Assert.Throws<ArgumentException>(
            () => new Instrument(Id, "EUR 1Y10Y", OverTheCounter, Usd, QuoteConvention.NormalVolatilityBp, Listing, null, swaption));
    }
}
