using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Conventions;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Business.Tests.Instruments;

/// <summary>
/// One common definition (venue, currency, quote convention, trading rules) and terms per asset class: the notional
/// price × quantity × multiplier holds for every tradable instrument, and inconsistent definitions are refused.
/// </summary>
public sealed class InstrumentDefinitionTests
{
    private static readonly Venue _overTheCounter = new("XOFF");
    private static readonly Venue _cme = new("XCME");
    private static readonly Currency _eur = new("EUR");
    private static readonly Currency _usd = new("USD");
    private static readonly ValidityPeriod _listing = ValidityPeriod.Since(Timestamp.UnixEpoch);
    private static readonly RateIndex _estr = new("ESTR", _eur, Tenor.Overnight, DayCountConvention.Act360);
    private static readonly RateIndex _sofr = new("SOFR", _usd, Tenor.Overnight, DayCountConvention.Act360);

    [Fact]
    public void Bond_quoted_in_percent_of_par_values_ten_bonds_at_99_50_at_9_950()
    {
        // Given a bond of face value 1 000, quoted in percent of par, with a multiplier of face value / 100
        var oat = new Instrument(
            new InstrumentId(10), "OAT 2.5% 2030", _overTheCounter, _eur, QuoteConvention.PercentOfPar, _listing,
            new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.001m))), Quantity.FromDecimal(1m), 10m),
            new BondTerms(
                new DateOnly(2020, 5, 25), new DateOnly(2030, 5, 25), 1_000m, new FixedCoupon(0.025m, CouponFrequency.Annual),
                DayCountConvention.ActActIcma, BusinessDayConvention.Following, 2, RedemptionType.Bullet));

        // When ten bonds are valued at 99.50
        var value = MarketValue(oat, Price.FromDecimal(99.50m), Quantity.FromDecimal(10m));

        // Then the generic notional gives the cash value, without any bond-specific rule
        Assert.Equal(9_950m, value);
    }

    [Fact]
    public void Future_contract_value_uses_its_point_value()
    {
        // Given an E-mini S&P 500 future worth 50 USD per index point
        var es = new Instrument(
            new InstrumentId(11), "E-mini S&P 500 March 2027", _cme, _usd, QuoteConvention.Price, _listing,
            new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.25m))), Quantity.FromDecimal(1m), 50m),
            new FutureTerms("ES", new ContractMonth(2027, 3), new DateOnly(2027, 3, 19), SettlementMethod.Cash, new InstrumentId(1)));

        // When two contracts are valued at 6 000 points
        var value = MarketValue(es, Price.FromDecimal(6_000m), Quantity.FromDecimal(2m));

        // Then their value is 600 000 USD
        Assert.Equal(600_000m, value);
    }

    [Fact]
    public void Instrument_known_only_for_research_cannot_be_traded()
    {
        // Given a share imported for research, whose vendor gives no tick size yet
        var share = new Instrument(
            new InstrumentId(12), "Research share", new Venue("XPAR"), _eur, QuoteConvention.Price, _listing, null,
            new EquityTerms(EquityKind.CommonStock));

        // When the trading layer checks whether it can be traded
        // Then it is refused, while its definition stays usable for research
        Assert.False(share.IsTradable);
        Assert.Equal(AssetClass.Equity, share.AssetClass);
    }

    [Fact]
    public void Cross_currency_swap_exchanges_notionals_and_a_single_currency_swap_does_not()
    {
        // Given the legs of a EUR/USD basis swap: €STR against SOFR
        var estrLeg = new FloatingLeg(
            _eur, CouponFrequency.Quarterly, DayCountConvention.Act360, BusinessDayConvention.ModifiedFollowing, _estr, 0m,
            RateCompounding.CompoundedInArrears);
        var sofrLeg = new FloatingLeg(
            _usd, CouponFrequency.Quarterly, DayCountConvention.Act360, BusinessDayConvention.ModifiedFollowing, _sofr, 0m,
            RateCompounding.CompoundedInArrears);

        // When the standard 5-year swap is defined with and without notional exchange
        var withExchange = new SwapTerms(new Tenor(5, TenorUnit.Year), estrLeg, sofrLeg, 2, NotionalExchange.InitialAndFinal);

        // Then only the definition with exchange is accepted, as a cross-currency swap
        Assert.True(withExchange.IsCrossCurrency);
        Assert.Throws<ArgumentException>(() => new SwapTerms(new Tenor(5, TenorUnit.Year), estrLeg, sofrLeg, 2, NotionalExchange.None));
    }

    [Fact]
    public void Fx_pair_quoted_in_its_base_currency_is_refused()
    {
        // Given the EUR/USD pair, whose price is in USD
        var eurUsd = new FxTerms(_eur, _usd);

        // When it is defined with EUR as quote currency
        // Then the definition is refused as inconsistent
        Assert.Throws<ArgumentException>(
            () => new Instrument(new InstrumentId(13), "EUR/USD", _overTheCounter, _eur, QuoteConvention.Price, _listing, null, eurUsd));
    }

    private static decimal MarketValue(Instrument instrument, Price price, Quantity quantity)
        => Notional.Of(price, quantity).ToDecimal() * instrument.Trading!.Multiplier;
}
