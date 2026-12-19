using Njord.Domain.Currencies;
using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Currencies;

public sealed class CurrencyDefinitionTests
{
    [Fact]
    public void Main_currency_settles_in_itself()
    {
        var yen = new CurrencyDefinition(new Currency("JPY"), "Japanese yen", 0);

        Assert.False(yen.IsSubunit);
        Assert.Equal(new Currency("JPY"), yen.SettlementCurrency);
        Assert.Equal(1m, yen.ToSettlement);
        Assert.Equal("JPY Japanese yen (0 decimals)", yen.ToString());
    }

    [Fact]
    public void Subunit_text_shows_its_value()
        => Assert.Equal(
            "GBX Pence (0 decimals, 0.01 GBP)",
            new CurrencyDefinition(new Currency("GBX"), "Pence", 0, new Currency("GBP"), 0.01m).ToString());

    [Fact]
    public void Invalid_definitions_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new CurrencyDefinition(Currency.None, "None", 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CurrencyDefinition(new Currency("EUR"), "Euro", 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CurrencyDefinition(new Currency("EUR"), "Euro", -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CurrencyDefinition(new Currency("GBX"), "Pence", 0, new Currency("GBP"), 0m));
        Assert.Throws<ArgumentException>(() => new CurrencyDefinition(new Currency("EUR"), " ", 2));
    }
}
