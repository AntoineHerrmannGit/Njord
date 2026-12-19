using Njord.Domain.Chains;
using static Njord.Domain.Tests.Chains.ChainSamples;

namespace Njord.Domain.Tests.Chains;

public sealed class RollRuleTests
{
    private static readonly DateOnly _heldSince = new(2027, 1, 4);

    [Fact]
    public void Fixed_rule_rolls_trading_days_before_the_last_trading_day()
    {
        var fiveDays = new DaysBeforeExpiryRoll(5, Weekdays);
        var lastDay = new DaysBeforeExpiryRoll(0, Weekdays);

        Assert.Equal(new DateOnly(2027, 3, 12), fiveDays.RollDate(March, June, _heldSince, ContractActivityTable.Empty));
        Assert.Equal(new DateOnly(2027, 3, 19), lastDay.RollDate(March, June, _heldSince, ContractActivityTable.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DaysBeforeExpiryRoll(-1, Weekdays));
    }

    [Fact]
    public void Activity_rule_rolls_the_day_after_the_next_contract_becomes_more_active()
    {
        var activity = new ContractActivityTable(
        [
            new DailyActivity(March.Id, new DateOnly(2027, 3, 8), Q(100m), Q(500m)),
            new DailyActivity(June.Id, new DateOnly(2027, 3, 8), Q(50m), Q(400m)),
            new DailyActivity(March.Id, new DateOnly(2027, 3, 9), Q(80m), Q(450m)),
            new DailyActivity(June.Id, new DateOnly(2027, 3, 9), Q(120m), Q(440m)),
        ]);

        var byVolume = new ActivityCrossoverRoll(ActivityMeasure.Volume, 2, Weekdays).RollDate(March, June, _heldSince, activity);
        var byOpenInterest = new ActivityCrossoverRoll(ActivityMeasure.OpenInterest, 2, Weekdays)
            .RollDate(March, June, _heldSince, activity);

        // Volume crosses on Tuesday 9th: roll on Wednesday 10th. Open interest never crosses: roll at the deadline.
        Assert.Equal(new DateOnly(2027, 3, 10), byVolume);
        Assert.Equal(new DateOnly(2027, 3, 17), byOpenInterest);
    }

    [Fact]
    public void Activity_rule_without_data_rolls_at_the_deadline()
    {
        var rule = new ActivityCrossoverRoll(ActivityMeasure.Volume, 2, Weekdays);

        Assert.Equal(new DateOnly(2027, 3, 17), rule.RollDate(March, June, _heldSince, ContractActivityTable.Empty));
        Assert.Throws<ArgumentException>(() => new ActivityCrossoverRoll(ActivityMeasure.None, 2, Weekdays));
    }

    [Fact]
    public void Activity_table_rejects_two_activities_for_a_day()
    {
        var day = new DateOnly(2027, 3, 8);

        Assert.Throws<ArgumentException>(() => new ContractActivityTable(
            [new DailyActivity(March.Id, day, Q(1m), Q(1m)), new DailyActivity(March.Id, day, Q(2m), Q(2m))]));
        Assert.Throws<ArgumentException>(() => new DailyActivity(March.Id, day, Q(1m), Q(1m)).Of(ActivityMeasure.None));
    }
}
