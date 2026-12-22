using Njord.Domain.Rates;

namespace Njord.Domain.Tests.Rates;

public sealed class SvenssonCurveTests
{
    /// <summary>The curve of AAA euro area governments of 21 December 2026, as published by the ECB.</summary>
    private static readonly SvenssonCurve _ecb = new(
        new SvenssonParameters(1.6511221265, 1.0182126095, 1.7941013869, 6.3777192123, 0.9671439416, 15.917105409), 0.25, 30);

    [Theory]
    [InlineData(0.25, 2.7934829626)]
    [InlineData(1, 2.9580339919)]
    [InlineData(2, 2.9809112645)]
    [InlineData(5, 2.9965137489)]
    [InlineData(10, 3.2558361778)]
    [InlineData(30, 3.6431784039)]
    public void Rates_published_by_the_ecb_are_found_again(double years, double percent)
        => Assert.Equal(percent / 100, _ecb.ZeroRateAt(years), 1e-9);

    [Theory]
    [InlineData(1, 4.6589)]
    [InlineData(2, 4.6517)]
    [InlineData(10, 4.9169)]
    [InlineData(30, 5.4394)]
    public void Rates_published_by_the_fed_are_found_again(double years, double percent)
    {
        var fed = new SvenssonCurve(
            new SvenssonParameters(0.00271490779447161, 4.68026266095866, -566.572267426386, 577.476189401378, 13.6772455356718, 13.8484862423047), 1, 30);

        Assert.Equal(percent / 100, fed.ZeroRateAt(years), 1e-6);
    }

    [Fact]
    public void Curve_with_one_hump_gives_the_rates_of_the_fed_before_1980()
    {
        var fed = new SvenssonCurve(SvenssonParameters.NelsonSiegel(3.91760612208239, -1.2779552459795, -1.94939709504669, 0.339217585301823), 1, 7);

        Assert.Equal(0.029825, fed.ZeroRateAt(1), 1e-6);
        Assert.Equal(0.037612, fed.ZeroRateAt(7), 1e-6);
    }

    [Fact]
    public void Shortest_rate_is_the_level_plus_the_slope_and_the_curve_joins_it()
    {
        Assert.Equal((1.6511221265 + 1.0182126095) / 100, _ecb.ZeroRateAt(0), 1e-12);
        Assert.Equal(_ecb.ZeroRateAt(0), _ecb.ZeroRateAt(1e-6), 1e-7);
        Assert.Equal(1, _ecb.DiscountFactorAt(0));
    }

    [Fact]
    public void Two_periods_in_a_row_discount_like_the_whole()
    {
        var chained = _ecb.DiscountFactorAt(2) * Math.Exp(-_ecb.ForwardRateBetween(2, 5) * 3);

        Assert.Equal(_ecb.DiscountFactorAt(5), chained, 1e-12);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(30.01)]
    [InlineData(double.NaN)]
    public void Maturity_outside_the_curve_is_refused(double years)
        => Assert.Throws<ArgumentOutOfRangeException>(() => _ecb.ZeroRateAt(years));

    [Fact]
    public void Forward_period_must_end_after_it_starts()
        => Assert.Throws<ArgumentOutOfRangeException>(() => _ecb.ForwardRateBetween(2, 2));

    [Theory]
    [InlineData(double.NaN, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -999.99)]
    public void Impossible_parameter_is_refused(double beta0, double tau2)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new SvenssonParameters(beta0, 0, 0, 0, 1, tau2));

    [Theory]
    [InlineData(-1, 30)]
    [InlineData(1, 0.5)]
    [InlineData(0, 0)]
    public void Impossible_range_of_maturities_is_refused(double minimum, double maximum)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new SvenssonCurve(_ecb.Parameters, minimum, maximum));

    [Fact]
    public void Same_figures_are_recognised_and_a_revision_is_not()
    {
        var same = new SvenssonCurve(_ecb.Parameters, 0.25, 30);
        var revised = new SvenssonCurve(new SvenssonParameters(1.6511221266, 1.0182126095, 1.7941013869, 6.3777192123, 0.9671439416, 15.917105409), 0.25, 30);

        Assert.True(_ecb.HasSameFiguresAs(same));
        Assert.False(_ecb.HasSameFiguresAs(revised));
        Assert.False(_ecb.HasSameFiguresAs(new SvenssonCurve(_ecb.Parameters, 0.25, 20)));
        Assert.False(_ecb.HasSameFiguresAs(new ParYieldCurve([new ParYield(1, 3)])));
    }
}
