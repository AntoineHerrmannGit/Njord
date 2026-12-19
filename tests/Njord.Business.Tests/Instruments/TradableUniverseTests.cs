using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Conventions;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Engine.Instruments;

namespace Njord.Business.Tests.Instruments;

/// <summary>
/// At session start, the reference data is compiled into a compact table for the hot path. Instruments that cannot be
/// traded are reported to the user and trading goes on with the tradable universe; exposures computed on the hot path
/// match the business valuation.
/// </summary>
public sealed class TradableUniverseTests
{
    private static readonly Currency _usd = new("USD");
    private static readonly Currency _eur = new("EUR");
    private static readonly ValidityPeriod _listing = ValidityPeriod.Since(Timestamp.UnixEpoch);
    private static readonly DateOnly _tradingDay = new(2026, 12, 18);

    [Fact]
    public void Session_trades_the_tradable_universe_and_reports_what_it_leaves_out()
    {
        // Given reference data with a tradable share, an index and a share known only for research
        var share = Share(1, new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), 1m));
        var index = new Instrument(
            new InstrumentId(2), "S&P 500", new Venue("XCBO"), _usd, QuoteConvention.Price, _listing, null, new IndexTerms(
                IndexReturnType.PriceReturn));
        var researchOnly = Share(3, null);

        // When the session builds its tradable universe
        var universe = TradableUniverse.Build([share, index, researchOnly], _tradingDay, _tradingDay);

        // Then only the share can be traded, and the two others are reported with their reason for the user interface
        Assert.True(universe.Specs.TryGetSlot(share.Id, out _));
        Assert.False(universe.Specs.TryGetSlot(index.Id, out _));
        Assert.False(universe.Specs.TryGetSlot(researchOnly.Id, out _));
        Assert.Equal(["S&P 500", "Research share 3"], universe.Rejections.Select(rejection => rejection.InstrumentName));
        Assert.All(universe.Rejections, rejection => Assert.Equal(InstrumentRejectionReason.NotTradable, rejection.Reason));
    }

    [Fact]
    public void Hot_path_exposure_matches_the_business_value_of_a_bond_and_a_future()
    {
        // Given an OAT quoted in percent of par (multiplier 10) and an E-mini future (50 USD per point)
        var oat = new Instrument(
            new InstrumentId(10), "OAT 2.5% 2030", new Venue("XOFF"), _eur, QuoteConvention.PercentOfPar, _listing,
            new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.001m))), Quantity.FromDecimal(1m), 10m),
            new BondTerms(
                new DateOnly(2020, 5, 25), new DateOnly(2030, 5, 25), 1_000m, new FixedCoupon(0.025m, CouponFrequency.Annual),
                DayCountConvention.ActActIcma, BusinessDayConvention.Following, 2, RedemptionType.Bullet));
        var es = new Instrument(
            new InstrumentId(11), "E-mini S&P 500 March 2027", new Venue("XCME"), _usd, QuoteConvention.Price, _listing,
            new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.25m))), Quantity.FromDecimal(1m), 50m),
            new FutureTerms("ES", new ContractMonth(2027, 3), new DateOnly(2027, 3, 19), SettlementMethod.Cash, new InstrumentId(2)));
        var specs = TradableUniverse.Build([oat, es], _tradingDay, _tradingDay).Specs;

        // When the hot path computes the exposure of 10 bonds at 99.50 and of 2 contracts at 6 000
        var bondExposure = Spec(specs, oat.Id).ExposureOf(Price.FromDecimal(99.50m), Quantity.FromDecimal(10m));
        var futureExposure = Spec(specs, es.Id).ExposureOf(Price.FromDecimal(6_000m), Quantity.FromDecimal(2m));

        // Then it gives the business values, 9 950 EUR and 600 000 USD, exactly
        Assert.Equal(9_950m, bondExposure.ToDecimal());
        Assert.Equal(600_000m, futureExposure.ToDecimal());
    }

    [Fact]
    public void Order_exposure_is_checked_against_a_limit_without_floating_point()
    {
        // Given a share in the universe and an exposure limit of 1 000 000 USD, converted once at session start
        var rules = new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), 1m);
        var specs = TradableUniverse.Build([Share(1, rules)], _tradingDay, _tradingDay).Specs;
        var limit = Exposure.FromDecimal(1_000_000m);

        // When orders of 10 000 shares at 100.00 and at 100.01 are checked
        var atLimit = Spec(specs, new InstrumentId(1)).ExposureOf(Price.FromDecimal(100m), Quantity.FromDecimal(10_000m));
        var aboveLimit = Spec(specs, new InstrumentId(1)).ExposureOf(Price.FromDecimal(100.01m), Quantity.FromDecimal(10_000m));

        // Then the boundary is exact
        Assert.True(atLimit <= limit);
        Assert.False(aboveLimit <= limit);
    }

    [Fact]
    public void Expired_future_is_no_longer_tradable()
    {
        // Given a future whose last trading day is 19 March 2027
        var es = new Instrument(
            new InstrumentId(11), "E-mini S&P 500 March 2027", new Venue("XCME"), _usd, QuoteConvention.Price, _listing,
            new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.25m))), Quantity.FromDecimal(1m), 50m),
            new FutureTerms("ES", new ContractMonth(2027, 3), new DateOnly(2027, 3, 19), SettlementMethod.Cash, null));
        var spec = Spec(TradableUniverse.Build([es], _tradingDay, _tradingDay).Specs, es.Id);

        // When an order is checked on that day and on the next
        // Then it can trade on its last day, and no longer the day after
        Assert.True(spec.IsTradableAt(At(2027, 3, 19) + TimeSpanNs.FromSeconds(15 * 3600)));
        Assert.False(spec.IsTradableAt(At(2027, 3, 20)));
    }

    private static Instrument Share(int id, TradingRules? trading)
        => new(
            new InstrumentId(id), trading is null ? $"Research share {id}" : $"Share {id}", new Venue("XNAS"), _usd, QuoteConvention.Price,
            _listing,
            trading, new EquityTerms(EquityKind.CommonStock));

    private static InstrumentSpec Spec(InstrumentSpecTable specs, InstrumentId id)
        => specs.TryGetSlot(id, out var slot) ? specs[slot] : throw new InvalidOperationException($"{id} is not tradable.");

    private static Timestamp At(int year, int month, int day)
        => Timestamp.FromDateTime(new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc));
}
