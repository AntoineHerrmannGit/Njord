using Njord.Domain.Currencies;
using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Currencies;

public sealed class CurrencyTableTests
{
    private static readonly CurrencyTable _iso = CurrencyTable.Iso4217;

    [Theory]
    [InlineData("EUR", 2)]
    [InlineData("JPY", 0)]
    [InlineData("BHD", 3)]
    [InlineData("GBX", 0)]
    public void Built_in_table_knows_the_decimals_of_a_currency(string code, int decimals)
        => Assert.Equal(decimals, _iso.Get(new Currency(code)).Decimals);

    [Fact]
    public void Rounding_follows_the_decimals_of_the_currency_half_away_from_zero()
    {
        Assert.Equal(new Money(10.13m, new Currency("EUR")), _iso.Round(new Money(10.125m, new Currency("EUR"))));
        Assert.Equal(new Money(-10.13m, new Currency("EUR")), _iso.Round(new Money(-10.125m, new Currency("EUR"))));
        Assert.Equal(new Money(1_235m, new Currency("JPY")), _iso.Round(new Money(1_234.5m, new Currency("JPY"))));
        Assert.Equal(new Money(1.235m, new Currency("KWD")), _iso.Round(new Money(1.2345m, new Currency("KWD"))));
    }

    [Fact]
    public void Pence_settle_in_pounds()
    {
        var pence = _iso.Get(new Currency("GBX"));

        Assert.True(pence.IsSubunit);
        Assert.Equal(new Currency("GBP"), pence.SettlementCurrency);
        Assert.Equal(new Money(12.345m, new Currency("GBP")), _iso.ToSettlement(new Money(1_234.5m, new Currency("GBX"))));
        Assert.Equal(new Money(5m, new Currency("EUR")), _iso.ToSettlement(new Money(5m, new Currency("EUR"))));
    }

    [Fact]
    public void Unknown_currency_is_reported()
    {
        Assert.False(_iso.TryGet(new Currency("XYZ"), out _));
        Assert.Throws<ArgumentException>(() => _iso.Round(new Money(1m, new Currency("XYZ"))));
    }

    [Fact]
    public void Table_rejects_duplicates_and_orphan_subunits()
    {
        var euro = new CurrencyDefinition(new Currency("EUR"), "Euro", 2);
        var pence = new CurrencyDefinition(new Currency("GBX"), "Pence", 0, new Currency("GBP"), 0.01m);

        Assert.Throws<ArgumentException>(() => new CurrencyTable([euro, euro]));
        Assert.Throws<ArgumentException>(() => new CurrencyTable([euro, pence]));
    }
}
