using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Business.Tests.Currencies;

/// <summary>
/// Amounts carry their currency and stay exact until they are rounded to the decimal places of that currency. Prices
/// quoted in a sub-unit (London shares in pence) settle in the main currency, and a multi-currency portfolio is valued
/// in one currency with the exchange rates of the instant, through a pivot currency when a pair has no rate.
/// </summary>
public sealed class MultiCurrencyTests
{
    private static readonly Currency _eur = new("EUR");
    private static readonly Currency _usd = new("USD");
    private static readonly Currency _jpy = new("JPY");
    private static readonly Currency _gbp = new("GBP");
    private static readonly Currency _gbx = new("GBX");
    private static readonly CurrencyTable _currencies = CurrencyTable.Iso4217;

    [Fact]
    public void London_share_quoted_in_pence_settles_in_pounds()
    {
        // Given 1 000 shares of a London stock bought at 1 234.5 pence
        var exposure = Exposure.Of(Price.FromDecimal(1_234.5m), Quantity.FromDecimal(1_000m), Multiplier.One);

        // When the trade is settled
        var settled = _currencies.Round(_currencies.ToSettlement(Money.FromExposure(exposure, _gbx)));

        // Then 12 345 pounds are paid, not 1 234 500
        Assert.Equal(new Money(12_345m, _gbp), settled);
    }

    [Fact]
    public void Fractions_of_a_cent_add_up_before_rounding()
    {
        // Given three fills whose fees are 0.004 euro each
        var fee = new Money(0.004m, _eur);

        // When the fees are summed, then rounded for the statement
        var total = fee + fee + fee;

        // Then the statement shows 0.01 euro, where rounding each fee first would have shown zero
        Assert.Equal(new Money(0.01m, _eur), _currencies.Round(total));
        Assert.Equal(Money.Zero(_eur), _currencies.Round(fee) + _currencies.Round(fee) + _currencies.Round(fee));
    }

    [Fact]
    public void Yen_amounts_have_no_decimals()
    {
        // Given a P&L of 1 234.56 yen
        // When it is rounded for display
        // Then it shows 1 235 yen
        Assert.Equal(new Money(1_235m, _jpy), _currencies.Round(new Money(1_234.56m, _jpy)));
    }

    [Fact]
    public void Portfolio_is_valued_in_euros_through_the_dollar()
    {
        // Given positions in dollars, yen and pence, and rates quoted against the dollar only
        var rates = new ExchangeRateTable(
            _currencies,
            _usd,
            [new ExchangeRate(_eur, _usd, 1.25m), new ExchangeRate(_usd, _jpy, 150m), new ExchangeRate(_gbp, _usd, 1.5m)]);
        Money[] positions = [new Money(1_000m, _usd), new Money(150_000m, _jpy), new Money(50_000m, _gbx)];

        // When the portfolio is valued in euros
        var total = Money.Zero(_eur);
        foreach (var position in positions)
        {
            Assert.True(rates.TryConvert(position, _eur, out var inEuros));
            total += inEuros;
        }

        // Then 1 000 USD = 800 EUR, 150 000 JPY = 1 000 USD = 800 EUR, 500 GBP = 750 USD = 600 EUR
        Assert.Equal(new Money(2_200m, _eur), _currencies.Round(total));
    }

    [Fact]
    public void Amount_without_rate_is_reported_not_guessed()
    {
        // Given rates that do not link the Swiss franc
        var rates = new ExchangeRateTable(_currencies, _usd, [new ExchangeRate(_eur, _usd, 1.25m)]);

        // When a franc position is valued in euros
        var converted = rates.TryConvert(new Money(100m, new Currency("CHF")), _eur, out _);

        // Then the conversion fails explicitly
        Assert.False(converted);
    }
}
