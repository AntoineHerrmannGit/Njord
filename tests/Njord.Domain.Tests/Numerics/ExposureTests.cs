using Njord.Domain.Numerics;

namespace Njord.Domain.Tests.Numerics;

public sealed class ExposureTests
{
    private static readonly Multiplier _fifty = new(50 * Multiplier.Scale);

    [Fact]
    public void Exposure_is_price_times_quantity_times_multiplier()
    {
        var exposure = Exposure.Of(Price.FromDecimal(6_000.25m), Quantity.FromDecimal(2m), _fifty);

        Assert.Equal(600_025m, exposure.ToDecimal());
        Assert.Equal("600025", exposure.ToString());
    }

    [Fact]
    public void Fractional_multiplier_stays_exact()
    {
        var exposure = Exposure.Of(Price.FromDecimal(0.000000001m), Quantity.FromDecimal(0.000001m), new Multiplier(1));

        Assert.Equal(Int128.One, exposure.Raw);
        Assert.Equal(0.000000000000000000001m, exposure.ToDecimal());
    }

    [Fact]
    public void Sign_follows_the_quantity()
    {
        var sell = Exposure.Of(Price.FromDecimal(10m), Quantity.FromDecimal(-3m), Multiplier.One);

        Assert.Equal(-30m, sell.ToDecimal());
        Assert.Equal(Exposure.FromDecimal(30m), Exposure.Abs(sell));
        Assert.Equal(Exposure.FromDecimal(30m), -sell);
    }

    [Fact]
    public void Exposures_aggregate_and_compare_with_limits()
    {
        var limit = Exposure.FromDecimal(1_000_000_000m);
        var first = Exposure.FromDecimal(600_000_000.5m);
        var second = Exposure.FromDecimal(399_999_999.5m);

        Assert.Equal(limit, first + second);
        Assert.Equal(Exposure.FromDecimal(200_000_001m), first - second);
        Assert.True(first + second <= limit);
        Assert.False(first + second < limit);
        Assert.True(limit > first);
        Assert.True(limit >= first + second);
        Assert.True(first.CompareTo(second) > 0);
    }

    [Fact]
    public void Large_limits_convert_exactly_beyond_the_decimal_range_of_the_raw_value()
    {
        var limit = Exposure.FromDecimal(100_000_000_000_000_000m);

        Assert.Equal(100_000_000_000_000_000m, limit.ToDecimal());
        Assert.Equal(Exposure.Scale * 100_000_000_000_000_000, limit.Raw);
    }

    [Fact]
    public void Out_of_range_or_too_precise_amount_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Exposure.FromDecimal(1_000_000_000_000_000_000m));
        Assert.Throws<ArgumentOutOfRangeException>(() => Exposure.FromDecimal(0.0000000000000000000001m));
    }

    [Fact]
    public void Computing_an_exposure_does_not_allocate()
    {
        var price = Price.FromDecimal(101.25m);
        var quantity = Quantity.FromDecimal(100m);
        _ = Exposure.Of(price, quantity, _fifty);
        var before = GC.GetAllocatedBytesForCurrentThread();

        var total = Exposure.Zero;
        for (var iteration = 0; iteration < 10_000; iteration++)
        {
            total += Exposure.Of(price, quantity, _fifty);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.True(total > Exposure.Zero);
    }
}
