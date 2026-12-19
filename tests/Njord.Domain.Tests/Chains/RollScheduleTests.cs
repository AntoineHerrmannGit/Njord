using Njord.Domain.Chains;
using static Njord.Domain.Tests.Chains.ChainSamples;

namespace Njord.Domain.Tests.Chains;

public sealed class RollScheduleTests
{
    private readonly FutureChain _chain = new([March, April, June, September]);
    private readonly DaysBeforeExpiryRoll _rule = new(5, Weekdays);

    [Fact]
    public void Schedule_rolls_through_the_contracts_of_the_cycle()
    {
        var schedule = RollSchedule.Build(_chain, MonthCycle.Quarterly, _rule, ContractActivityTable.Empty, new DateOnly(2027, 1, 4));

        Assert.Equal(March.Id, schedule.FirstContract);
        Assert.Equal(
            [
                new RollPoint(new DateOnly(2027, 3, 12), March.Id, June.Id),
                new RollPoint(new DateOnly(2027, 6, 11), June.Id, September.Id),
            ],
            schedule.Rolls);
        Assert.Equal(March.Id, schedule.ContractHeldOn(new DateOnly(2027, 3, 11)));
        Assert.Equal(June.Id, schedule.ContractHeldOn(new DateOnly(2027, 3, 12)));
    }

    [Fact]
    public void Schedule_starting_after_a_roll_date_starts_with_the_following_contract()
    {
        var schedule = RollSchedule.Build(_chain, MonthCycle.Quarterly, _rule, ContractActivityTable.Empty, new DateOnly(2027, 3, 15));

        Assert.Equal(June.Id, schedule.FirstContract);
        Assert.Equal([new RollPoint(new DateOnly(2027, 6, 11), June.Id, September.Id)], schedule.Rolls);
    }

    [Fact]
    public void Every_month_cycle_rolls_into_the_monthly_contract()
    {
        var schedule = RollSchedule.Build(_chain, MonthCycle.All, _rule, ContractActivityTable.Empty, new DateOnly(2027, 1, 4));

        Assert.Equal(April.Id, schedule.Rolls[0].To);
        Assert.Equal(3, schedule.Rolls.Count);
    }

    [Fact]
    public void Schedule_needs_a_contract_still_trading()
        => Assert.Throws<ArgumentException>(
            () => RollSchedule.Build(_chain, MonthCycle.Quarterly, _rule, ContractActivityTable.Empty, new DateOnly(2027, 10, 1)));

    [Fact]
    public void Roll_point_text_shows_the_date_and_contracts()
        => Assert.Equal("2027-03-12: #11 → #13", new RollPoint(new DateOnly(2027, 3, 12), March.Id, June.Id).ToString());
}
