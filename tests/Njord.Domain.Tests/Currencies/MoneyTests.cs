using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Domain.Tests.Currencies;

public sealed class MoneyTests
{
    private static readonly Currency _eur = new("EUR");
    private static readonly Currency _usd = new("USD");

    [Fact]
    public void Amounts_of_the_same_currency_add_up_exactly()
    {
        var total = new Money(0.001m, _eur) + new Money(0.002m, _eur) - new Money(0.0005m, _eur);

        Assert.Equal(new Money(0.0025m, _eur), total);
        Assert.Equal(new Money(-0.0025m, _eur), -total);
        Assert.Equal(new Money(0.00025m, _eur), total * 0.1m);
    }

    [Fact]
    public void Amounts_of_different_currencies_cannot_be_combined()
    {
        Assert.Throws<InvalidOperationException>(() => new Money(1m, _eur) + new Money(1m, _usd));
        Assert.Throws<InvalidOperationException>(() => new Money(1m, _eur) - new Money(1m, _usd));
    }

    [Fact]
    public void Amount_needs_a_currency()
        => Assert.Throws<ArgumentException>(() => new Money(1m, Currency.None));

    [Fact]
    public void Exposure_becomes_an_amount_of_the_instrument_currency()
    {
        var exposure = Exposure.Of(Price.FromDecimal(101.25m), Quantity.FromDecimal(3m), new Multiplier(50 * Multiplier.Scale));

        Assert.Equal(new Money(15_187.5m, _usd), Money.FromExposure(exposure, _usd));
    }

    [Fact]
    public void Zero_and_text()
    {
        Assert.True(Money.Zero(_eur).IsZero);
        Assert.Equal("1234.5 EUR", new Money(1234.5m, _eur).ToString());
    }
}
