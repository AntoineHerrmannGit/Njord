using System.Globalization;
using Njord.Domain.Instruments;

namespace Njord.Domain.Currencies;

/// <summary>
/// The price of one currency in another: one unit of <see cref="Base"/> is worth <see cref="Rate"/> units of
/// <see cref="Quote"/>, e.g. EUR/USD at 1.0850. Off the hot path.
/// </summary>
public readonly record struct ExchangeRate
{
    /// <summary>Creates a rate.</summary>
    /// <exception cref="ArgumentException">A currency is undefined, both are the same, or the rate is not strictly positive.</exception>
    public ExchangeRate(Currency baseCurrency, Currency quote, decimal rate)
    {
        if (!baseCurrency.IsDefined || !quote.IsDefined || baseCurrency == quote)
        {
            throw new ArgumentException($"An exchange rate needs two distinct currencies ({baseCurrency}/{quote}).", nameof(quote));
        }

        Base = baseCurrency;
        Quote = quote;
        Rate = Guard.Positive(rate);
    }

    /// <summary>The currency priced.</summary>
    public Currency Base { get; }

    /// <summary>The currency the price is in.</summary>
    public Currency Quote { get; }

    /// <summary>Units of <see cref="Quote"/> for one unit of <see cref="Base"/>.</summary>
    public decimal Rate { get; }

    /// <summary>The same rate seen from the other side, e.g. USD/EUR from EUR/USD.</summary>
    public ExchangeRate Inverse()
        => new(Quote, Base, 1m / Rate);

    /// <summary>
    /// <paramref name="money"/> converted to the other currency of the pair, unrounded.
    /// </summary>
    /// <exception cref="ArgumentException">The amount is in neither currency of the pair.</exception>
    public Money Convert(Money money)
    {
        if (money.Currency == Base)
        {
            return new Money(money.Amount * Rate, Quote);
        }

        if (money.Currency == Quote)
        {
            return new Money(money.Amount / Rate, Base);
        }

        throw new ArgumentException($"An amount in {money.Currency} cannot be converted with {this}.", nameof(money));
    }

    /// <summary>Invariant text, e.g. <c>EUR/USD 1.0850</c>.</summary>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{Base}/{Quote} {Rate}");
}
