using Njord.Domain.Numerics;

namespace Njord.Domain.Tests.Numerics;

public sealed class TickSizeTests
{
    private readonly TickSize _quarter = new(Price.FromDecimal(0.25m));

    [Theory]
    [InlineData("101.25", true)]
    [InlineData("101.30", false)]
    [InlineData("-0.75", true)]
    [InlineData("-0.70", false)]
    [InlineData("0", true)]
    public void Price_is_on_tick_when_a_whole_number_of_increments(string price, bool expected)
    {
        Assert.Equal(expected, _quarter.IsOnTick(Parse(price)));
    }

    [Theory]
    [InlineData("101.30", "101.25", "101.50", "101.25")]
    [InlineData("101.40", "101.25", "101.50", "101.50")]
    [InlineData("101.375", "101.25", "101.50", "101.50")]
    [InlineData("101.25", "101.25", "101.25", "101.25")]
    [InlineData("-0.70", "-0.75", "-0.50", "-0.75")]
    [InlineData("-0.60", "-0.75", "-0.50", "-0.50")]
    [InlineData("-0.625", "-0.75", "-0.50", "-0.50")]
    public void Price_rounds_to_the_surrounding_ticks(string price, string down, string up, string nearest)
    {
        var value = Parse(price);

        Assert.Equal(Parse(down), _quarter.RoundDown(value));
        Assert.Equal(Parse(up), _quarter.RoundUp(value));
        Assert.Equal(Parse(nearest), _quarter.RoundNearest(value));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    public void Tick_size_must_be_strictly_positive(string increment)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TickSize(Parse(increment)));
    }

    private static Price Parse(string text)
        => Price.TryParse(text, out var price) ? price : throw new ArgumentException($"Invalid price {text}.", nameof(text));
}
