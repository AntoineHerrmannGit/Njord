using Njord.Domain.Currencies;
using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Currencies;

public sealed class ExchangeRateTests
{
    private static readonly Currency _eur = new("EUR");
    private static readonly Currency _usd = new("USD");
    private static readonly ExchangeRate _eurUsd = new(_eur, _usd, 1.25m);

    [Fact]
    public void Rate_converts_both_ways()
    {
        Assert.Equal(new Money(125m, _usd), _eurUsd.Convert(new Money(100m, _eur)));
        Assert.Equal(new Money(100m, _eur), _eurUsd.Convert(new Money(125m, _usd)));
    }

    [Fact]
    public void Inverse_rate_swaps_the_currencies()
        => Assert.Equal(new ExchangeRate(_usd, _eur, 0.8m), _eurUsd.Inverse());

    [Fact]
    public void Amount_in_another_currency_cannot_be_converted()
        => Assert.Throws<ArgumentException>(() => _eurUsd.Convert(new Money(1m, new Currency("JPY"))));

    [Fact]
    public void Invalid_rates_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new ExchangeRate(_eur, _eur, 1m));
        Assert.Throws<ArgumentException>(() => new ExchangeRate(Currency.None, _eur, 1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExchangeRate(_eur, _usd, 0m));
        Assert.Equal("EUR/USD 1.25", _eurUsd.ToString());
    }
}
