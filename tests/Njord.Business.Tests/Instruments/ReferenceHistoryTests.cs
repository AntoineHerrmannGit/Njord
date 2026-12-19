using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Engine.Instruments;

namespace Njord.Business.Tests.Instruments;

/// <summary>
/// The reference data is bitemporal: each version of an instrument holds for a period (valid time) and is known from the
/// instant Njord recorded it (knowledge time). A backtest sees each day with the characteristics of that day; it can use
/// today's knowledge, corrections included, or replay exactly what was known when it first ran.
/// </summary>
public sealed class ReferenceHistoryTests
{
    private static readonly InstrumentId _shareId = new(1);
    private static readonly Currency _eur = new("EUR");
    private static readonly ValidityPeriod _listing = ValidityPeriod.Since(At(2010, 1, 4));
    private static readonly Timestamp _tickChange = At(2020, 1, 2);
    private static readonly Timestamp _firstLoad = At(2018, 6, 1);
    private static readonly Timestamp _tickChangeRecorded = At(2019, 12, 15);

    [Fact]
    public void Backtest_day_uses_the_tick_table_of_that_day()
    {
        // Given a share whose tick moved from 0.01 to 0.005 on 2 January 2020, a change recorded in December 2019
        var reference = new ReferenceHistory([TickChangeHistory()]);

        // When a backtest builds its universe for a day of 2019 and a day of 2020, with today's knowledge
        var tick2019 = TickOn(reference, PointInTime.WithLatestKnowledge(At(2019, 3, 1)), Price.FromDecimal(10.005m));
        var tick2020 = TickOn(reference, PointInTime.WithLatestKnowledge(At(2020, 3, 2)), Price.FromDecimal(10.005m));

        // Then 10.005 is off the grid in 2019 and on the grid in 2020
        Assert.False(tick2019);
        Assert.True(tick2020);
    }

    [Fact]
    public void Backtest_replays_what_was_known_when_it_first_ran()
    {
        // Given the same history, and a backtest of 2020 that first ran in November 2019, before the change was recorded
        var reference = new ReferenceHistory([TickChangeHistory()]);
        var asKnownThen = new PointInTime(At(2020, 3, 2), At(2019, 11, 1));

        // When it is replayed as known then
        var onGrid = TickOn(reference, asKnownThen, Price.FromDecimal(10.005m));

        // Then it uses the tick known at the time, 0.01, and reproduces its first results
        Assert.False(onGrid);
    }

    [Fact]
    public void Correction_is_seen_only_with_knowledge_after_it()
    {
        // Given a lot size recorded as 10 in 2018, then corrected to 1 over the whole history in 2021
        var history = new InstrumentHistory([Version(Rules(0.01m, lot: 10m), _listing, _firstLoad)])
            .Record(Version(Rules(0.01m, lot: 1m), _listing, At(2021, 5, 3)));

        // When 2019 is seen as known in 2020, and with today's knowledge
        Assert.True(history.TryGetAt(new PointInTime(At(2019, 3, 1), At(2020, 1, 1)), out var before));
        Assert.True(history.TryGetAt(PointInTime.WithLatestKnowledge(At(2019, 3, 1)), out var after));

        // Then the lot size is 10 before the correction, 1 after it
        var rulesBefore = Assert.IsType<TradingRules>(before.Trading);
        var rulesAfter = Assert.IsType<TradingRules>(after.Trading);
        Assert.Equal(Quantity.FromDecimal(10m), rulesBefore.LotSize);
        Assert.Equal(Quantity.FromDecimal(1m), rulesAfter.LotSize);
    }

    [Fact]
    public void Instrument_not_yet_recorded_is_absent_from_a_replay()
    {
        // Given a share first recorded in 2021, although listed since 2010
        var reference = new ReferenceHistory([new InstrumentHistory([Version(Rules(0.01m), _listing, At(2021, 1, 4))])]);

        // When 2019 is replayed as known in 2020
        var instruments = reference.InstrumentsAt(new PointInTime(At(2019, 3, 1), At(2020, 1, 1)));

        // Then the share is not in the reference data of that replay
        Assert.Empty(instruments);
    }

    private static InstrumentHistory TickChangeHistory()
        => new InstrumentHistory([Version(Rules(0.01m), _listing, _firstLoad)])
            .Record(Version(Rules(0.01m), new ValidityPeriod(_listing.From, _tickChange), _tickChangeRecorded))
            .Record(Version(Rules(0.005m), ValidityPeriod.Since(_tickChange), _tickChangeRecorded));

    private static bool TickOn(ReferenceHistory reference, PointInTime at, Price price)
    {
        var day = DateOnly.FromDateTime(at.ValidAt.ToDateTime());
        var universe = TradableUniverse.Build(reference.InstrumentsAt(at), day, day);
        Assert.True(universe.Specs.TryGetSlot(_shareId, out var slot));
        return universe.TickTables.IsOnTick(universe.Specs[slot].TickTable, price);
    }

    private static InstrumentVersion Version(TradingRules rules, ValidityPeriod validity, Timestamp recordedAt)
        => new(
            new Instrument(
                _shareId, "Sample share", new Venue("XPAR"), _eur, QuoteConvention.Price, _listing, rules, new EquityTerms(
                    EquityKind.CommonStock)),
            validity,
            recordedAt);

    private static TradingRules Rules(decimal tick, decimal lot = 1m)
        => new(TickTable.Constant(new TickSize(Price.FromDecimal(tick))), Quantity.FromDecimal(lot), 1m);

    private static Timestamp At(int year, int month, int day)
        => Timestamp.FromDateTime(new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc));
}
