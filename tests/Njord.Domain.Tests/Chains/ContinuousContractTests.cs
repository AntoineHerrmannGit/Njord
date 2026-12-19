using Njord.Domain.Chains;
using Njord.Domain.Numerics;
using static Njord.Domain.Tests.Chains.ChainSamples;

namespace Njord.Domain.Tests.Chains;

public sealed class ContinuousContractTests
{
    private static readonly DateOnly _beforeFirstRoll = new(2027, 3, 11);
    private static readonly DateOnly _betweenRolls = new(2027, 4, 1);
    private static readonly DateOnly _afterLastRoll = new(2027, 7, 1);

    private readonly RollSchedule _schedule = RollSchedule.Build(
        new FutureChain([March, June, September]),
        MonthCycle.Quarterly,
        new DaysBeforeExpiryRoll(5, Weekdays),
        ContractActivityTable.Empty,
        new DateOnly(2027, 1, 4));

    [Fact]
    public void Difference_adjustment_shifts_earlier_prices_by_the_later_gaps()
    {
        var series = ContinuousContract.Build(_schedule, ContinuousAdjustment.Difference, Gaps, out var skipped);

        // Gaps: +2 at the first roll, -1 at the second.
        Assert.Empty(skipped);
        Assert.Equal(P(101m), series.Adjust(P(100m), _beforeFirstRoll));
        Assert.Equal(P(99m), series.Adjust(P(100m), _betweenRolls));
        Assert.Equal(P(100m), series.Adjust(P(100m), _afterLastRoll));
    }

    [Fact]
    public void Ratio_adjustment_multiplies_earlier_prices_by_the_later_ratios()
    {
        var series = ContinuousContract.Build(_schedule, ContinuousAdjustment.Ratio, Gaps, out _);

        var expected = Math.Round(100m * 1.02m * (104m / 105m), 9, MidpointRounding.AwayFromZero);

        Assert.Equal(P(expected), series.Adjust(P(100m), _beforeFirstRoll));
        Assert.Equal(P(100m), series.Adjust(P(100m), _afterLastRoll));
    }

    [Fact]
    public void Unadjusted_series_keeps_raw_prices_and_follows_the_contract_held()
    {
        var series = ContinuousContract.Build(_schedule, ContinuousAdjustment.Unadjusted, Gaps, out _);

        Assert.Equal(P(100m), series.Adjust(P(100m), _beforeFirstRoll));
        Assert.Equal(March.Id, series.ContractOn(_beforeFirstRoll));
        Assert.Equal(June.Id, series.ContractOn(_betweenRolls));
    }

    [Fact]
    public void Roll_without_prices_is_reported()
    {
        var series = ContinuousContract.Build(
            _schedule, ContinuousAdjustment.Difference, _ => new RollPrices(Price.Undefined, P(100m)), out var skipped);

        Assert.Equal(_schedule.Rolls, skipped);
        Assert.Empty(series.Gaps);
        Assert.Throws<ArgumentException>(() => ContinuousContract.Build(_schedule, ContinuousAdjustment.None, Gaps, out _));
    }

    [Fact]
    public void Gap_text_shows_difference_and_ratio()
        => Assert.Equal("2027-03-12: +2 (×1.02)", new RollGap(new DateOnly(2027, 3, 12), 2m, 1.02m).ToString());

    private static RollPrices Gaps(RollPoint roll)
        => roll.From == March.Id ? new RollPrices(P(100m), P(102m)) : new RollPrices(P(105m), P(104m));
}
