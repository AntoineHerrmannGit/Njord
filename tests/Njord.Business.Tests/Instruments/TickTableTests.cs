using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Engine.Instruments;

namespace Njord.Business.Tests.Instruments;

/// <summary>
/// Prices move by steps that depend on the price band (tick tables, e.g. MiFID II); a constant tick is a table with one
/// band and also applies to negative prices. The session stores each distinct table once and validates, rounds and moves
/// prices on the hot path.
/// </summary>
public sealed class TickTableTests
{
    private static readonly Currency _eur = new("EUR");
    private static readonly Currency _usd = new("USD");
    private static readonly ValidityPeriod _listing = ValidityPeriod.Since(Timestamp.UnixEpoch);
    private static readonly DateOnly _tradingDay = new(2026, 12, 18);

    private static readonly TickTable _equityTable = new(
        "SAMPLE-EQUITY",
        [
            new TickBand(P(0m), Tick(0.0001m)),
            new TickBand(P(1m), Tick(0.0005m)),
            new TickBand(P(5m), Tick(0.001m)),
            new TickBand(P(10m), Tick(0.005m)),
            new TickBand(P(50m), Tick(0.01m)),
        ]);

    [Fact]
    public void Order_price_is_validated_against_the_band_of_the_price()
    {
        // Given a share traded with a banded tick table
        var (specs, ticks) = Session(Share(1, _equityTable));
        var table = specs[0].TickTable;

        // When orders are priced at 9.999, 10.001 and 10.005
        // Then 9.999 is valid (tick 0.001 below 10), 10.001 is not and 10.005 is (tick 0.005 from 10)
        Assert.True(ticks.IsOnTick(table, P(9.999m)));
        Assert.False(ticks.IsOnTick(table, P(10.001m)));
        Assert.True(ticks.IsOnTick(table, P(10.005m)));
    }

    [Fact]
    public void Improving_a_quote_by_one_tick_crosses_a_threshold_on_the_grid()
    {
        // Given a best offer at 10.005 and a best bid at 9.999 on a banded table
        var (specs, ticks) = Session(Share(1, _equityTable));
        var table = specs[0].TickTable;

        // When a seller improves the offer by one tick, and a buyer improves the bid by one tick
        Assert.True(ticks.TryOffset(table, P(10.005m), -1, out var improvedOffer));
        Assert.True(ticks.TryOffset(table, P(9.999m), 1, out var improvedBid));

        // Then the offer moves to 10.000 with the tick above 10, and the bid reaches 10.000 with the tick below
        Assert.Equal(P(10m), improvedOffer);
        Assert.Equal(P(10m), improvedBid);
    }

    [Fact]
    public void Passive_prices_are_rounded_away_from_the_market()
    {
        // Given a fair value of 10.0037 computed by a strategy on a banded table
        var (specs, ticks) = Session(Share(1, _equityTable));
        var table = specs[0].TickTable;

        // When a passive buy and a passive sell are priced
        Assert.True(ticks.TryRoundDown(table, P(10.0037m), out var buy));
        Assert.True(ticks.TryRoundUp(table, P(10.0037m), out var sell));

        // Then the buy rounds down and the sell rounds up, on the 0.005 grid
        Assert.Equal(P(10m), buy);
        Assert.Equal(P(10.005m), sell);
    }

    [Fact]
    public void Negative_futures_price_follows_a_constant_tick()
    {
        // Given a crude oil future with a constant tick of 0.01, as when WTI settled at -37.63 in April 2020
        var crude = new Instrument(
            new InstrumentId(2), "WTI May 2020", new Venue("XNYM"), _usd, QuoteConvention.Price, _listing,
            new TradingRules(TickTable.Constant(Tick(0.01m)), Quantity.FromDecimal(1m), 1_000m),
            new FutureTerms("CL", new ContractMonth(2020, 5), new DateOnly(2020, 4, 21), SettlementMethod.Physical, null));
        var (specs, ticks) = Session(crude);
        var table = specs[0].TickTable;

        // When orders are priced at -37.63, and one tick lower
        // Then the negative price is on the grid and moves by 0.01
        Assert.True(ticks.IsOnTick(table, P(-37.63m)));
        Assert.True(ticks.TryOffset(table, P(-37.63m), -1, out var lower));
        Assert.Equal(P(-37.64m), lower);
    }

    [Fact]
    public void Banded_table_refuses_a_negative_price()
    {
        // Given a share traded with a banded tick table
        var (specs, ticks) = Session(Share(1, _equityTable));

        // When an order is priced below zero
        // Then the price is off the grid
        Assert.False(ticks.IsOnTick(specs[0].TickTable, P(-0.01m)));
    }

    [Fact]
    public void Shares_of_the_same_liquidity_band_share_one_table()
    {
        // Given three shares on the same tick table and one future on a constant tick
        var future = new Instrument(
            new InstrumentId(4), "Euro Stoxx 50 March 2027", new Venue("XEUR"), _eur, QuoteConvention.Price, _listing,
            new TradingRules(TickTable.Constant(Tick(1m)), Quantity.FromDecimal(1m), 10m),
            new FutureTerms("FESX", new ContractMonth(2027, 3), new DateOnly(2027, 3, 19), SettlementMethod.Cash, null));

        // When the session builds its universe
        var universe = TradableUniverse.Build(
            [Share(1, _equityTable), Share(2, _equityTable), Share(3, _equityTable), future], _tradingDay, _tradingDay);

        // Then the shares' table is stored once, next to the future's
        Assert.Equal(2, universe.TickTables.Count);
    }

    private static (InstrumentSpec[] Specs, TickTableSet Ticks) Session(Instrument instrument)
    {
        var universe = TradableUniverse.Build([instrument], _tradingDay, _tradingDay);
        Assert.True(universe.Specs.TryGetSlot(instrument.Id, out var slot));
        return ([universe.Specs[slot]], universe.TickTables);
    }

    private static Instrument Share(int id, TickTable tickTable)
        => new(
            new InstrumentId(id), $"Share {id}", new Venue("XPAR"), _eur, QuoteConvention.Price, _listing,
            new TradingRules(tickTable, Quantity.FromDecimal(1m), 1m), new EquityTerms(EquityKind.CommonStock));

    private static TickSize Tick(decimal increment)
        => new(Price.FromDecimal(increment));

    private static Price P(decimal value)
        => Price.FromDecimal(value);
}
