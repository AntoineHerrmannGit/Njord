using Njord.Domain.Currencies;
using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Currencies;

public sealed class ExchangeRateTableTests
{
    private static readonly Currency _eur = new("EUR");
    private static readonly Currency _usd = new("USD");
    private static readonly Currency _jpy = new("JPY");
    private static readonly Currency _gbp = new("GBP");
    private static readonly Currency _gbx = new("GBX");

    private readonly ExchangeRateTable _rates = new(
        CurrencyTable.Iso4217,
        _usd,
        [new ExchangeRate(_eur, _usd, 1.25m), new ExchangeRate(_usd, _jpy, 150m), new ExchangeRate(_gbp, _usd, 1.5m)]);

    [Fact]
    public void Direct_and_inverted_pairs_are_used()
    {
        Assert.True(_rates.TryConvert(new Money(100m, _eur), _usd, out var dollars));
        Assert.True(_rates.TryConvert(new Money(300m, _jpy), _usd, out var fromYen));

        Assert.Equal(new Money(125m, _usd), dollars);
        Assert.Equal(new Money(2m, _usd), fromYen);
    }

    [Fact]
    public void Pair_without_rate_goes_through_the_pivot()
    {
        Assert.True(_rates.TryConvert(new Money(100m, _eur), _jpy, out var yen));

        Assert.Equal(new Money(18_750m, _jpy), yen);
    }

    [Fact]
    public void Pence_convert_through_pounds()
    {
        Assert.True(_rates.TryConvert(new Money(1_000m, _gbx), _usd, out var dollars));
        Assert.True(_rates.TryConvert(new Money(15m, _usd), _gbx, out var pence));
        Assert.True(_rates.TryConvert(new Money(250m, _gbx), _gbp, out var pounds));

        Assert.Equal(new Money(15m, _usd), dollars);
        Assert.Equal(new Money(1_000m, _gbx), pence);
        Assert.Equal(new Money(2.5m, _gbp), pounds);
    }

    [Fact]
    public void Missing_rate_or_unknown_currency_is_reported()
    {
        Assert.False(_rates.TryConvert(new Money(1m, new Currency("CHF")), _eur, out var unchanged));
        Assert.False(_rates.TryConvert(new Money(1m, new Currency("XYZ")), _eur, out _));
        Assert.Equal(new Money(1m, new Currency("CHF")), unchanged);
    }

    [Fact]
    public void Invalid_tables_are_rejected()
    {
        var eurUsd = new ExchangeRate(_eur, _usd, 1.25m);

        Assert.Throws<ArgumentException>(() => new ExchangeRateTable(CurrencyTable.Iso4217, _gbx, []));
        Assert.Throws<ArgumentException>(() => new ExchangeRateTable(CurrencyTable.Iso4217, _usd, [new ExchangeRate(_gbx, _usd, 0.015m)]));
        Assert.Throws<ArgumentException>(() => new ExchangeRateTable(CurrencyTable.Iso4217, _usd, [eurUsd, eurUsd.Inverse()]));
    }
}
