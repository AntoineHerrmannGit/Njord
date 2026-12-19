using Njord.Domain.Numerics;

namespace Njord.Domain.Tests.Numerics;

public sealed class QuantityTests
{
    private static readonly Quantity _hundred = Quantity.FromDecimal(100m);

    [Fact]
    public void Scale_is_one_millionth()
    {
        Assert.Equal(100_000_000, _hundred.Raw);
        Assert.Equal(6, Quantity.DecimalPlaces);
    }

    [Fact]
    public void Quantities_add_subtract_negate_and_scale()
    {
        var fill = Quantity.FromDecimal(30.5m);

        Assert.Equal(Quantity.FromDecimal(130.5m), _hundred + fill);
        Assert.Equal(Quantity.FromDecimal(69.5m), _hundred - fill);
        Assert.Equal(Quantity.FromDecimal(-100m), -_hundred);
        Assert.Equal(Quantity.FromDecimal(300m), _hundred * 3);
        Assert.Equal(_hundred, Quantity.Abs(-_hundred));
    }

    [Fact]
    public void Quantities_are_ordered_by_value()
    {
        var larger = new Quantity(_hundred.Raw + 1);
        var same = new Quantity(_hundred.Raw);

        Assert.True(_hundred < larger);
        Assert.True(larger > _hundred);
        Assert.True(_hundred <= same);
        Assert.True(_hundred >= same);
        Assert.True(larger.CompareTo(_hundred) > 0);
        Assert.Equal(_hundred, Quantity.Min(_hundred, larger));
        Assert.Equal(larger, Quantity.Max(_hundred, larger));
    }

    [Fact]
    public void Only_strictly_positive_quantities_are_positive()
    {
        Assert.True(_hundred.IsPositive);
        Assert.False(Quantity.Zero.IsPositive);
        Assert.False((-_hundred).IsPositive);
    }

    [Fact]
    public void Large_notionals_in_units_fit_in_range()
    {
        var tenBillion = Quantity.FromDecimal(10_000_000_000m);

        Assert.Equal(10_000_000_000m, tenBillion.ToDecimal());
    }

    [Theory]
    [InlineData("0.0000001")]
    [InlineData("9300000000000")]
    public void Decimal_finer_than_the_scale_or_out_of_range_is_rejected(string text)
    {
        var value = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Throws<ArgumentOutOfRangeException>(() => Quantity.FromDecimal(value));
    }

    [Fact]
    public void Double_conversion_rounds_to_the_scale()
    {
        Assert.Equal(Quantity.FromDecimal(0.3m), Quantity.FromDouble(0.1 + 0.2));
        Assert.Equal(100.0, _hundred.ToDouble());
    }

    [Theory]
    [InlineData("1500.5")]
    [InlineData("-0.000001")]
    [InlineData("0")]
    public void Text_round_trips_without_trailing_zeros(string text)
    {
        Assert.True(Quantity.TryParse(text, out var quantity));
        Assert.Equal(text, quantity.ToString());
    }

    [Theory]
    [InlineData("1,5")]
    [InlineData("0.0000001")]
    public void Malformed_or_too_fine_text_is_refused(string text)
    {
        Assert.False(Quantity.TryParse(text, out _));
    }
}
