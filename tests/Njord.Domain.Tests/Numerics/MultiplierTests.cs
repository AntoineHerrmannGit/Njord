using Njord.Domain.Numerics;

namespace Njord.Domain.Tests.Numerics;

public sealed class MultiplierTests
{
    [Theory]
    [InlineData("1")]
    [InlineData("50")]
    [InlineData("12.5")]
    [InlineData("12500000")]
    [InlineData("0.000001")]
    public void Decimal_multiplier_converts_exactly(string text)
    {
        var value = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        Assert.True(Multiplier.TryFromDecimal(value, out var multiplier));
        Assert.Equal(value, multiplier.ToDecimal());
        Assert.Equal(text, multiplier.ToString());
    }

    [Theory]
    [InlineData("0.0000001")]
    [InlineData("10000000000000")]
    public void Too_precise_or_too_large_multiplier_is_refused(string text)
    {
        var value = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        Assert.False(Multiplier.TryFromDecimal(value, out _));
    }

    [Fact]
    public void One_is_one_million_raw_units()
    {
        Assert.Equal(1_000_000, Multiplier.One.Raw);
    }
}
