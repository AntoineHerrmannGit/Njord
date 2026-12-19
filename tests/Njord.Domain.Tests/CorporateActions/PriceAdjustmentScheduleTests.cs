using Njord.Domain.CorporateActions;
using Njord.Domain.Numerics;
using static Njord.Domain.Tests.CorporateActions.CorporateActionSamples;

namespace Njord.Domain.Tests.CorporateActions;

public sealed class PriceAdjustmentScheduleTests
{
    private static readonly DateOnly _splitDate = new(2026, 3, 2);
    private static readonly DateOnly _dividendDate = new(2026, 9, 1);
    private readonly CorporateAction[] _actions =
    [
        new Split(Share, _splitDate, Recorded, new ShareRatio(2, 1)),
        new CashDividend(Share, _dividendDate, Recorded, Dollars(1m), _dividendDate.AddDays(14)),
    ];

    [Fact]
    public void Factors_apply_to_prices_before_each_ex_date()
    {
        var schedule = PriceAdjustmentSchedule.Build(
            _actions, PriceAdjustment.TotalReturn, _ => AdjustmentPrices.FromClose(P(50m)), out var skipped);

        Assert.Empty(skipped);
        Assert.Equal(0.5m * 0.98m, schedule.CumulativeFactorOn(_splitDate.AddDays(-1)));
        Assert.Equal(0.98m, schedule.CumulativeFactorOn(_splitDate));
        Assert.Equal(1m, schedule.CumulativeFactorOn(_dividendDate));
        Assert.Equal(P(49m), schedule.Adjust(P(100m), _splitDate.AddDays(-1)));
    }

    [Fact]
    public void Capital_adjustment_ignores_cash_dividends_and_raw_ignores_everything()
    {
        var capital = PriceAdjustmentSchedule.Build(_actions, PriceAdjustment.Capital, _ => AdjustmentPrices.FromClose(P(50m)), out _);
        var raw = PriceAdjustmentSchedule.Build(_actions, PriceAdjustment.Raw, _ => AdjustmentPrices.FromClose(P(50m)), out _);

        Assert.Equal(0.5m, capital.CumulativeFactorOn(_splitDate.AddDays(-1)));
        Assert.Empty(raw.Factors);
    }

    [Fact]
    public void Action_without_prices_is_reported()
    {
        var schedule = PriceAdjustmentSchedule.Build(
            _actions, PriceAdjustment.TotalReturn, _ => AdjustmentPrices.FromClose(Price.Undefined), out var skipped);

        Assert.Single(schedule.Factors);
        Assert.IsType<CashDividend>(Assert.Single(skipped));
    }

    [Fact]
    public void Undefined_price_stays_undefined_and_adjustment_must_be_set()
    {
        Assert.Equal(Price.Undefined, PriceAdjustmentSchedule.None.Adjust(Price.Undefined, _splitDate));
        Assert.Throws<ArgumentException>(
            () => PriceAdjustmentSchedule.Build(_actions, PriceAdjustment.None, _ => AdjustmentPrices.FromClose(P(50m)), out _));
        Assert.Equal("0.25 before 2026-06-15", new AdjustmentFactor(ExDate, 0.25m).ToString());
    }
}
