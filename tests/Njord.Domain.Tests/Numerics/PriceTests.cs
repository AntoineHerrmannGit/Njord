using Njord.Domain.Numerics;

namespace Njord.Domain.Tests.Numerics;

public sealed class PriceTests
{
    private static readonly Price _price = Price.FromDecimal(101.25m);

    [Fact]
    public void Scale_is_one_billionth()
    {
        Assert.Equal(101_250_000_000, _price.Raw);
        Assert.Equal(9, Price.DecimalPlaces);
    }

    [Fact]
    public void Prices_add_subtract_negate_and_scale()
    {
        var offset = Price.FromDecimal(0.05m);

        Assert.Equal(Price.FromDecimal(101.30m), _price + offset);
        Assert.Equal(Price.FromDecimal(101.20m), _price - offset);
        Assert.Equal(Price.FromDecimal(-101.25m), -_price);
        Assert.Equal(Price.FromDecimal(0.15m), offset * 3);
    }

    [Fact]
    public void Prices_are_ordered_by_value()
    {
        var higher = new Price(_price.Raw + 1);
        var same = new Price(_price.Raw);

        Assert.True(_price < higher);
        Assert.True(higher > _price);
        Assert.True(_price <= same);
        Assert.True(_price >= same);
        Assert.True(_price.CompareTo(higher) < 0);
        Assert.Equal(_price, Price.Min(_price, higher));
        Assert.Equal(higher, Price.Max(_price, higher));
    }

    [Fact]
    public void Negative_prices_are_valid()
    {
        var negative = Price.FromDecimal(-37.63m);

        Assert.True(negative.IsDefined);
        Assert.Equal(-37.63m, negative.ToDecimal());
    }

    [Fact]
    public void Undefined_price_is_distinct_from_every_defined_price()
    {
        Assert.False(Price.Undefined.IsDefined);
        Assert.True(Price.Zero.IsDefined);
        Assert.True(Price.Undefined < Price.FromDecimal(-9_000_000_000m));
        Assert.Equal("Undefined", Price.Undefined.ToString());
        Assert.True(double.IsNaN(Price.Undefined.ToDouble()));
        Assert.Throws<InvalidOperationException>(() => Price.Undefined.ToDecimal());
    }

    [Fact]
    public void Arithmetic_overflow_wraps_without_throwing()
    {
        var wrapped = new Price(long.MaxValue) + new Price(1);

        Assert.Equal(long.MinValue, wrapped.Raw);
    }

    [Theory]
    [InlineData("0.0000000001")]
    [InlineData("9300000000")]
    [InlineData("-9300000000")]
    public void Decimal_finer_than_the_scale_or_out_of_range_is_rejected(string text)
    {
        var value = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Throws<ArgumentOutOfRangeException>(() => Price.FromDecimal(value));
    }

    [Fact]
    public void Range_limits_convert_exactly()
    {
        var highest = Price.FromDecimal(9_223_372_036.854775807m);
        var lowest = Price.FromDecimal(-9_223_372_036.854775807m);

        Assert.Equal(long.MaxValue, highest.Raw);
        Assert.Equal(-long.MaxValue, lowest.Raw);
        Assert.True(lowest.IsDefined);
    }

    [Fact]
    public void Double_conversion_rounds_to_the_scale()
    {
        Assert.Equal(Price.FromDecimal(0.3m), Price.FromDouble(0.1 + 0.2));
        Assert.Equal(new Price(2), Price.FromDouble(0.0000000025, MidpointRounding.ToEven));
        Assert.Equal(new Price(3), Price.FromDouble(0.0000000025, MidpointRounding.AwayFromZero));
        Assert.Equal(101.25, _price.ToDouble());
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1e10)]
    public void Double_not_finite_or_out_of_range_is_rejected(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Price.FromDouble(value));
    }

    [Theory]
    [InlineData("101.25", 101_250_000_000)]
    [InlineData("-0.000000001", -1)]
    [InlineData("42", 42_000_000_000)]
    public void Text_is_parsed_with_the_invariant_culture(string text, long expectedRaw)
    {
        Assert.True(Price.TryParse(text, out var price));
        Assert.Equal(expectedRaw, price.Raw);
    }

    [Theory]
    [InlineData("")]
    [InlineData("101,25")]
    [InlineData("1e3")]
    [InlineData("0.0000000001")]
    [InlineData("abc")]
    public void Malformed_or_too_fine_text_is_refused(string text)
    {
        Assert.False(Price.TryParse(text, out var price));
        Assert.False(price.IsDefined);
    }

    [Theory]
    [InlineData("101.25")]
    [InlineData("-0.000000001")]
    [InlineData("42")]
    [InlineData("0")]
    public void Text_has_no_trailing_zeros_and_round_trips(string text)
    {
        Assert.True(Price.TryParse(text, out var price));
        Assert.Equal(text, price.ToString());
    }
}
