using System.Globalization;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Domain.Currencies;

/// <summary>
/// An amount of a currency, outside the hot path: P&amp;L, cash, fees, valuations. Exact in base 10 (<see cref="decimal"/>),
/// not rounded until <see cref="CurrencyTable.Round"/> is called, so sums of fractions of a cent stay exact. Adding
/// amounts of different currencies is a bug: convert them first.
/// </summary>
public readonly record struct Money
{
    /// <summary>Creates an amount.</summary>
    /// <exception cref="ArgumentException"><paramref name="currency"/> is undefined.</exception>
    public Money(decimal amount, Currency currency)
    {
        if (!currency.IsDefined)
        {
            throw new ArgumentException("An amount needs a currency.", nameof(currency));
        }

        Amount = amount;
        Currency = currency;
    }

    /// <summary>The amount, unrounded.</summary>
    public decimal Amount { get; }

    /// <summary>The currency.</summary>
    public Currency Currency { get; }

    /// <summary>True for a zero amount.</summary>
    public bool IsZero
        => Amount == 0m;

    /// <summary>Zero in <paramref name="currency"/>.</summary>
    public static Money Zero(Currency currency)
        => new(0m, currency);

    /// <summary>The amount of an exposure computed on the hot path, in the currency of the instrument.</summary>
    public static Money FromExposure(Exposure exposure, Currency currency)
        => new(exposure.ToDecimal(), currency);

    /// <summary>Sum of two amounts of the same currency.</summary>
    /// <exception cref="InvalidOperationException">The currencies differ.</exception>
    public static Money operator +(Money left, Money right)
        => new(left.Amount + right.Amount, SameCurrency(left, right));

    /// <summary>Difference of two amounts of the same currency.</summary>
    /// <exception cref="InvalidOperationException">The currencies differ.</exception>
    public static Money operator -(Money left, Money right)
        => new(left.Amount - right.Amount, SameCurrency(left, right));

    /// <summary>The opposite amount.</summary>
    public static Money operator -(Money money)
        => new(-money.Amount, money.Currency);

    /// <summary>The amount multiplied by <paramref name="factor"/>, e.g. a fee rate.</summary>
    public static Money operator *(Money money, decimal factor)
        => new(money.Amount * factor, money.Currency);

    /// <summary>Invariant text, e.g. <c>1234.5 EUR</c>.</summary>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{Amount} {Currency}");

    private static Currency SameCurrency(Money left, Money right)
    {
        if (left.Currency != right.Currency)
        {
            throw new InvalidOperationException(
                $"Cannot combine amounts in {left.Currency} and {right.Currency}: convert them first.");
        }

        return left.Currency;
    }
}
