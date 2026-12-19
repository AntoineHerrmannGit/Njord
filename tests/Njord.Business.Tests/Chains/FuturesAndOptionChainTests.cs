using Njord.Domain.Calendars;
using Njord.Domain.Chains;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Business.Tests.Chains;

/// <summary>
/// The contracts of a futures product form a chain. Each strategy chooses when to roll: a fixed number of trading days
/// before expiry, counted with the product calendar, or the day after the next contract becomes more active, without
/// using future data. Continuous series for research are unadjusted, difference-adjusted or ratio-adjusted. Options on
/// an underlying form a chain by expiry, strike and right.
/// </summary>
public sealed class FuturesAndOptionChainTests
{
    private static readonly InstrumentId _index = new(7);
    private static readonly TradingCalendar _chicago = new(
        "CME-EQUITY",
        "America/Chicago",
        WeeklySchedule.Weekdays(DaySchedule.OneSession(new TimeOnly(17, 0), new TimeOnly(16, 0), opensPreviousDay: true)),
        [SpecialDay.Holiday(new DateOnly(2027, 3, 15), "Sample holiday")]);

    private static readonly Instrument _march = Future(11, 3, 19);
    private static readonly Instrument _april = Future(12, 4, 16);
    private static readonly Instrument _june = Future(13, 6, 18);
    private static readonly FutureChain _chain = new([_march, _april, _june]);

    [Fact]
    public void Fixed_roll_counts_trading_days_with_the_product_calendar()
    {
        // Given the March contract expiring on Friday 19th, and a holiday on Monday 15th
        var rule = new DaysBeforeExpiryRoll(5, _chicago);

        // When a strategy on the quarterly cycle rolls five trading days before expiry
        var schedule = RollSchedule.Build(_chain, MonthCycle.Quarterly, rule, ContractActivityTable.Empty, new DateOnly(2027, 1, 4));

        // Then it skips April and rolls into June on Thursday 11th, the holiday not counting as a trading day
        Assert.Equal([new RollPoint(new DateOnly(2027, 3, 11), _march.Id, _june.Id)], schedule.Rolls);
    }

    [Fact]
    public void Activity_roll_decides_with_the_volume_known_at_the_close()
    {
        // Given the June contract out-trading March for the first time on Tuesday 9th
        var activity = new ContractActivityTable(
        [
            new DailyActivity(_march.Id, new DateOnly(2027, 3, 8), Q(900_000m), Q(2_000_000m)),
            new DailyActivity(_june.Id, new DateOnly(2027, 3, 8), Q(700_000m), Q(1_500_000m)),
            new DailyActivity(_march.Id, new DateOnly(2027, 3, 9), Q(600_000m), Q(1_800_000m)),
            new DailyActivity(_june.Id, new DateOnly(2027, 3, 9), Q(1_100_000m), Q(1_700_000m)),
        ]);
        var rule = new ActivityCrossoverRoll(ActivityMeasure.Volume, 1, _chicago);

        // When a strategy rolls on volume
        var schedule = RollSchedule.Build(_chain, MonthCycle.Quarterly, rule, activity, new DateOnly(2027, 1, 4));

        // Then it rolls on Wednesday 10th: Tuesday's volume is only known at Tuesday's close
        Assert.Equal(new DateOnly(2027, 3, 10), schedule.Rolls[0].Date);
        Assert.Equal(_march.Id, schedule.ContractHeldOn(new DateOnly(2027, 3, 9)));
    }

    [Fact]
    public void Continuous_series_bridges_the_roll_gap_by_difference_or_ratio()
    {
        // Given a roll from March, closing at 5000, into June, closing at 5050
        var schedule = RollSchedule.Build(
            _chain, MonthCycle.Quarterly, new DaysBeforeExpiryRoll(5, _chicago), ContractActivityTable.Empty, new DateOnly(2027, 1, 4));
        var prices = new RollPrices(P(5_000m), P(5_050m));

        // When a March price of 4900 from February is read in each continuous series
        var february = new DateOnly(2027, 2, 1);
        var unadjusted = ContinuousContract.Build(schedule, ContinuousAdjustment.Unadjusted, _ => prices, out _);
        var difference = ContinuousContract.Build(schedule, ContinuousAdjustment.Difference, _ => prices, out _);
        var ratio = ContinuousContract.Build(schedule, ContinuousAdjustment.Ratio, _ => prices, out _);

        // Then it reads 4900 raw, 4950 shifted by the 50-point gap, 4949 scaled by 1.01
        Assert.Equal(P(4_900m), unadjusted.Adjust(P(4_900m), february));
        Assert.Equal(P(4_950m), difference.Adjust(P(4_900m), february));
        Assert.Equal(P(4_949m), ratio.Adjust(P(4_900m), february));
    }

    [Fact]
    public void Strategy_picks_the_at_the_money_option_of_the_first_expiry()
    {
        // Given calls on the index at 4900, 5000 and 5100 for March, and at 5000 for June
        var march = new DateOnly(2027, 3, 19);
        var june = new DateOnly(2027, 6, 18);
        var chain = new OptionChain(
            _index,
            [Call(101, 4_900m, march), Call(102, 5_000m, march), Call(103, 5_100m, march), Call(104, 5_000m, june)]);

        // When the index trades at 5030 on 1 March
        Assert.True(chain.TryGetExpiryOnOrAfter(new DateOnly(2027, 3, 1), out var expiry));
        Assert.True(chain.TryGetNearestStrike(expiry, P(5_030m), OptionRight.Call, out var atTheMoney));

        // Then the strategy picks the March 5000 call
        Assert.Equal(march, expiry);
        Assert.Equal(new InstrumentId(102), atTheMoney.Id);
    }

    private static Instrument Future(int id, int month, int lastTradingDay)
        => new(
            new InstrumentId(id), $"ES 2027-{month:00}", new Venue("XCME"), new Currency("USD"), QuoteConvention.Price,
            ValidityPeriod.Since(Timestamp.UnixEpoch), null,
            new FutureTerms(
                "ES", new ContractMonth(2027, month), new DateOnly(2027, month, lastTradingDay), SettlementMethod.Cash, _index));

    private static Instrument Call(int id, decimal strike, DateOnly expiry)
        => new(
            new InstrumentId(id), $"Call {strike} {expiry:yyyy-MM-dd}", new Venue("XCBO"), new Currency("USD"), QuoteConvention.Price,
            ValidityPeriod.Since(Timestamp.UnixEpoch), null,
            new OptionTerms(_index, OptionRight.Call, P(strike), ExerciseStyle.European, expiry, SettlementMethod.Cash));

    private static Price P(decimal value)
        => Price.FromDecimal(value);

    private static Quantity Q(decimal value)
        => Quantity.FromDecimal(value);
}
