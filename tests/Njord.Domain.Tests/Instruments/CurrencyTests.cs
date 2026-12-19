using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Instruments;

public sealed class CurrencyTests
{
    [Theory]
    [InlineData("USD")]
    [InlineData("EUR")]
    [InlineData("JPY")]
    public void Iso_code_round_trips(string code)
    {
        var currency = new Currency(code);

        Assert.True(currency.IsDefined);
        Assert.Equal(code, currency.ToString());
    }

    [Theory]
    [InlineData("US")]
    [InlineData("USDT")]
    [InlineData("usd")]
    [InlineData("US1")]
    public void Malformed_code_is_rejected(string code)
    {
        Assert.Throws<ArgumentException>(() => new Currency(code));
        Assert.False(Currency.TryParse(code, out var currency));
        Assert.False(currency.IsDefined);
    }

    [Fact]
    public void Currencies_are_equal_by_code()
    {
        Assert.Equal(new Currency("EUR"), new Currency("EUR"));
        Assert.NotEqual(new Currency("EUR"), new Currency("USD"));
        Assert.Equal("None", Currency.None.ToString());
    }
}
