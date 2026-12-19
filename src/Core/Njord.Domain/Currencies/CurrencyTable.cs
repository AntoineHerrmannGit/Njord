using System.Diagnostics.CodeAnalysis;
using Njord.Domain.Instruments;

namespace Njord.Domain.Currencies;

/// <summary>
/// The definitions of the currencies amounts can be in: decimal places for rounding, and the settlement currency of
/// sub-units such as pence. <see cref="Iso4217"/> holds the built-in table.
/// </summary>
public sealed class CurrencyTable
{
    private readonly Dictionary<Currency, CurrencyDefinition> _byCurrency;

    /// <summary>Creates a table.</summary>
    /// <exception cref="ArgumentException">
    /// Two definitions share a code, or a sub-unit settles in a currency missing from the table or itself a sub-unit.
    /// </exception>
    public CurrencyTable(IReadOnlyList<CurrencyDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        _byCurrency = [];
        foreach (var definition in definitions)
        {
            ArgumentNullException.ThrowIfNull(definition, nameof(definitions));
            if (!_byCurrency.TryAdd(definition.Currency, definition))
            {
                throw new ArgumentException($"Two definitions for {definition.Currency}.", nameof(definitions));
            }
        }

        foreach (var definition in definitions.Where(definition => definition.IsSubunit))
        {
            var settles = _byCurrency.TryGetValue(definition.SettlementCurrency, out var settlement) && !settlement.IsSubunit;
            if (!settles)
            {
                throw new ArgumentException(
                    $"{definition.Currency} settles in {definition.SettlementCurrency}, which is not a main currency of the table.",
                    nameof(definitions));
            }
        }
    }

    /// <summary>The built-in table of the ISO 4217 currencies most used in trading, with the GBX, ZAC and ILA sub-units.</summary>
    public static CurrencyTable Iso4217 { get; } = new(Currencies.Iso4217.Definitions);

    /// <summary>The definition of <paramref name="currency"/>; false when the table does not know it.</summary>
    public bool TryGet(Currency currency, [NotNullWhen(true)] out CurrencyDefinition? definition)
        => _byCurrency.TryGetValue(currency, out definition);

    /// <summary>The definition of <paramref name="currency"/>.</summary>
    /// <exception cref="ArgumentException">The table does not know the currency.</exception>
    public CurrencyDefinition Get(Currency currency)
    {
        if (TryGet(currency, out var definition))
        {
            return definition;
        }

        throw new ArgumentException($"Unknown currency {currency}.", nameof(currency));
    }

    /// <summary>
    /// <paramref name="money"/> rounded to the decimal places of its currency, half away from zero, e.g. for settlement,
    /// a statement or display.
    /// </summary>
    /// <exception cref="ArgumentException">The table does not know the currency.</exception>
    public Money Round(Money money)
    {
        var definition = Get(money.Currency);
        return new Money(Math.Round(money.Amount, definition.Decimals, MidpointRounding.AwayFromZero), money.Currency);
    }

    /// <summary>
    /// <paramref name="money"/> in its settlement currency, unrounded: pence become pounds; a main currency is unchanged.
    /// </summary>
    /// <exception cref="ArgumentException">The table does not know the currency.</exception>
    public Money ToSettlement(Money money)
    {
        var definition = Get(money.Currency);
        return new Money(money.Amount * definition.ToSettlement, definition.SettlementCurrency);
    }
}
