using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Tests.Instruments.Conventions;

public sealed class TenorTests
{
    [Theory]
    [InlineData("1D", 1, TenorUnit.Day)]
    [InlineData("2W", 2, TenorUnit.Week)]
    [InlineData("6M", 6, TenorUnit.Month)]
    [InlineData("10Y", 10, TenorUnit.Year)]
    public void Market_notation_round_trips(string text, int count, TenorUnit unit)
    {
        Assert.True(Tenor.TryParse(text, out var tenor));
        Assert.Equal(new Tenor(count, unit), tenor);
        Assert.Equal(text, tenor.ToString());
    }

    [Fact]
    public void Overnight_is_one_day()
    {
        Assert.True(Tenor.TryParse("ON", out var tenor));
        Assert.Equal(Tenor.Overnight, tenor);
        Assert.Equal("1D", tenor.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("Y")]
    [InlineData("0Y")]
    [InlineData("-1M")]
    [InlineData("3Q")]
    [InlineData("1.5Y")]
    public void Malformed_notation_is_refused(string text)
    {
        Assert.False(Tenor.TryParse(text, out var tenor));
        Assert.False(tenor.IsDefined);
    }

    [Fact]
    public void Invalid_tenor_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Tenor(0, TenorUnit.Year));
        Assert.Throws<ArgumentException>(() => new Tenor(1, TenorUnit.None));
        Assert.Equal("None", default(Tenor).ToString());
    }
}
