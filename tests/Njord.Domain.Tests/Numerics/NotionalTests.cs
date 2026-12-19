using Njord.Domain.Numerics;

namespace Njord.Domain.Tests.Numerics;

public sealed class NotionalTests
{
    [Fact]
    public void Notional_is_the_exact_product_of_price_and_quantity()
    {
        var notional = Notional.Of(Price.FromDecimal(101.25m), Quantity.FromDecimal(2_500.5m));

        Assert.Equal(253_175.625m, notional.ToDecimal());
        Assert.Equal("253175.625", notional.ToString());
    }

    [Fact]
    public void Product_of_the_largest_values_does_not_overflow()
    {
        var notional = Notional.Of(new Price(long.MaxValue), new Quantity(long.MaxValue));

        Assert.Equal((Int128)long.MaxValue * long.MaxValue, notional.Raw);
    }

    [Fact]
    public void Sign_follows_price_and_quantity()
    {
        var sell = Notional.Of(Price.FromDecimal(10m), Quantity.FromDecimal(-3m));

        Assert.Equal(-30m, sell.ToDecimal());
        Assert.Equal(Notional.FromDecimal(30m), Notional.Abs(sell));
        Assert.Equal(Notional.FromDecimal(30m), -sell);
    }

    [Fact]
    public void Notionals_aggregate_and_compare()
    {
        var first = Notional.FromDecimal(1_000.5m);
        var second = Notional.FromDecimal(250m);
        var same = Notional.FromDecimal(1_000.5m);

        Assert.Equal(Notional.FromDecimal(1_250.5m), first + second);
        Assert.Equal(Notional.FromDecimal(750.5m), first - second);
        Assert.True(second < first);
        Assert.True(first > second);
        Assert.True(first <= same);
        Assert.True(first >= same);
        Assert.True(first.CompareTo(second) > 0);
        Assert.Equal(Notional.Zero, first - same);
    }

    [Fact]
    public void Scale_is_price_scale_times_quantity_scale()
    {
        Assert.Equal((Int128)1_000_000_000_000_000, Notional.Scale);
        Assert.Equal(Notional.Scale, Notional.FromDecimal(1m).Raw);
    }

    [Fact]
    public void Amount_finer_than_the_scale_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Notional.FromDecimal(0.0000000000000001m));
    }
}
