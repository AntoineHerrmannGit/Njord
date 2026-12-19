using System.Globalization;
using Njord.Domain.Instruments;

namespace Njord.Domain.Currencies;

/// <summary>
/// What a currency code means for amounts: its number of decimal places, and for a sub-unit used to quote prices
/// (pence <c>GBX</c>, South African cents <c>ZAC</c>), the currency it settles in and the conversion factor.
/// </summary>
public sealed record CurrencyDefinition
{
    /// <summary>Creates the definition of a currency that settles in itself.</summary>
    /// <exception cref="ArgumentException">The currency is undefined or the decimal places are out of range.</exception>
    public CurrencyDefinition(Currency currency, string name, int decimals)
        : this(currency, name, decimals, currency, 1m)
    {
    }

    /// <summary>Creates the definition of a sub-unit, e.g. <c>GBX</c>: settles in <c>GBP</c> with a factor of 0.01.</summary>
    /// <param name="currency">The code.</param>
    /// <param name="name">Its name, e.g. <c>Pound sterling pence</c>.</param>
    /// <param name="decimals">Decimal places of an amount, from 0 to 4.</param>
    /// <param name="settlementCurrency">The currency amounts are settled in.</param>
    /// <param name="toSettlement">Value of one unit in the settlement currency, e.g. 0.01 for pence.</param>
    /// <exception cref="ArgumentException">
    /// A currency is undefined, the decimal places are out of range, or the factor is not strictly positive.
    /// </exception>
    public CurrencyDefinition(Currency currency, string name, int decimals, Currency settlementCurrency, decimal toSettlement)
    {
        if (!currency.IsDefined || !settlementCurrency.IsDefined)
        {
            throw new ArgumentException("A currency definition needs defined currencies.", nameof(currency));
        }

        if (decimals < 0 || decimals > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(decimals), decimals, "A currency has 0 to 4 decimal places.");
        }

        Currency = currency;
        Name = Guard.NotBlank(name);
        Decimals = decimals;
        SettlementCurrency = settlementCurrency;
        ToSettlement = Guard.Positive(toSettlement);
    }

    /// <summary>The code.</summary>
    public Currency Currency { get; }

    /// <summary>Its name, e.g. <c>Japanese yen</c>.</summary>
    public string Name { get; }

    /// <summary>Decimal places of an amount, e.g. 2 for EUR, 0 for JPY, 3 for BHD.</summary>
    public int Decimals { get; }

    /// <summary>The currency amounts are settled in: itself, or the main currency of a sub-unit.</summary>
    public Currency SettlementCurrency { get; }

    /// <summary>Value of one unit in the settlement currency: 1, or e.g. 0.01 for pence.</summary>
    public decimal ToSettlement { get; }

    /// <summary>True for a sub-unit that settles in another currency.</summary>
    public bool IsSubunit
        => SettlementCurrency != Currency;

    /// <summary>The definition, e.g. <c>GBX Pound sterling pence (0 decimals, 0.01 GBP)</c>.</summary>
    public override string ToString()
        => IsSubunit
            ? string.Create(CultureInfo.InvariantCulture, $"{Currency} {Name} ({Decimals} decimals, {ToSettlement} {SettlementCurrency})")
            : $"{Currency} {Name} ({Decimals} decimals)";
}
