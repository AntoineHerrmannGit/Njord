using Njord.Domain.Rates;

namespace Njord.Domain.Tests.Rates;

public sealed class ParYieldCurveTests
{
    /// <summary>The curve of the US Treasury of 21 December 2026.</summary>
    private static readonly ParYield[] _treasury =
    [
        new(1 / 12.0, 4.31), new(1.5 / 12, 4.38), new(2 / 12.0, 4.45), new(0.25, 4.45), new(4 / 12.0, 4.54), new(0.5, 4.65), new(1, 4.76),
        new(2, 4.86), new(3, 4.86), new(5, 4.86), new(7, 4.93), new(10, 5.02), new(20, 5.44), new(30, 5.41),
    ];

    [Fact]
    public void Flat_par_yield_is_a_flat_rate_compounded_twice_a_year()
    {
        var curve = new ParYieldCurve([new ParYield(0.5, 4), new ParYield(10, 4)]);

        Assert.Equal(Math.Pow(1.02, -2), curve.DiscountFactorAt(1), 1e-12);
        Assert.Equal(Math.Pow(1.02, -20), curve.DiscountFactorAt(10), 1e-12);
        Assert.Equal(2 * Math.Log(1.02), curve.ZeroRateAt(7.3), 1e-12);
    }

    [Theory]
    [InlineData(1, 4.76)]
    [InlineData(10, 5.02)]
    [InlineData(30, 5.41)]
    public void Bond_paying_its_par_yield_is_worth_its_face_value(int years, double percent)
    {
        var curve = new ParYieldCurve(_treasury);

        var value = curve.DiscountFactorAt(years);
        for (var payment = 1; payment <= years * 2; payment++)
        {
            value += percent / 100 / 2 * curve.DiscountFactorAt(payment * 0.5);
        }

        Assert.Equal(1, value, 1e-12);
    }

    [Fact]
    public void Bill_pays_once_at_its_end()
        => Assert.Equal(1 / (1 + (0.0445 * 0.25)), new ParYieldCurve(_treasury).DiscountFactorAt(0.25), 1e-12);

    [Fact]
    public void Rate_before_the_first_maturity_is_that_of_the_first()
    {
        var curve = new ParYieldCurve(_treasury);

        Assert.Equal(curve.ZeroRateAt(1 / 12.0), curve.ZeroRateAt(0), 1e-15);
        Assert.Equal(1 / 12.0, curve.MinimumYears);
        Assert.Equal(30, curve.MaximumYears);
    }

    [Fact]
    public void Forward_rate_is_constant_between_two_half_years()
    {
        var curve = new ParYieldCurve(_treasury);

        Assert.Equal(curve.ForwardRateBetween(4.5, 4.7), curve.ForwardRateBetween(4.7, 5), 1e-12);
    }

    [Fact]
    public void Curve_of_bills_only_stops_at_the_last_one()
    {
        var curve = new ParYieldCurve([new ParYield(0.25, 4)]);

        Assert.Equal(1 / 1.01, curve.DiscountFactorAt(0.25), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => curve.DiscountFactorAt(0.3));
    }

    [Fact]
    public void Impossible_yields_are_refused()
    {
        Assert.Throws<ArgumentException>(() => new ParYieldCurve([]));
        Assert.Throws<ArgumentException>(() => new ParYieldCurve([new ParYield(1, 4), new ParYield(1, 4)]));
        Assert.Throws<ArgumentException>(() => new ParYieldCurve([new ParYield(1, double.NaN)]));
        Assert.Throws<ArgumentException>(() => new ParYieldCurve([new ParYield(1, 4), new ParYield(1.7, 4)]));
        Assert.Throws<ArgumentException>(() => new ParYieldCurve([new ParYield(1, 1), new ParYield(30, 90)]));
    }

    [Fact]
    public void Same_figures_are_recognised_and_a_revision_is_not()
    {
        var curve = new ParYieldCurve([new ParYield(1, 4)]);

        Assert.True(curve.HasSameFiguresAs(new ParYieldCurve([new ParYield(1, 4)])));
        Assert.False(curve.HasSameFiguresAs(new ParYieldCurve([new ParYield(1, 4.01)])));
    }
}
