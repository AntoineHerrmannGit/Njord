using System.Collections.ObjectModel;
using Njord.Domain.Instruments;

namespace Njord.Domain.Currencies;

/// <summary>
/// The exchange rates of one instant, between main currencies, to convert amounts for a multi-currency portfolio. A pair
/// is used directly or inverted; a pair without rate goes through the <see cref="Pivot"/> currency, e.g. EUR → USD →
/// JPY. Sub-units are converted through their settlement currency: pence are pounds divided by 100. Off the hot path.
/// </summary>
public sealed class ExchangeRateTable
{
    private readonly CurrencyTable _currencies;
    private readonly Dictionary<(Currency Base, Currency Quote), ExchangeRate> _byPair;

    /// <summary>Creates a table.</summary>
    /// <param name="currencies">Definitions of the currencies, for sub-units.</param>
    /// <param name="pivot">Currency used for a pair without rate, usually USD.</param>
    /// <param name="rates">One rate at most per pair, whatever its direction, between main currencies.</param>
    /// <exception cref="ArgumentException">
    /// The pivot is not a main currency of the table, a rate involves a sub-unit or an unknown currency, or a pair has two rates.
    /// </exception>
    public ExchangeRateTable(CurrencyTable currencies, Currency pivot, IReadOnlyList<ExchangeRate> rates)
    {
        _currencies = Guard.NotNull(currencies);
        ArgumentNullException.ThrowIfNull(rates);
        if (!IsMainCurrency(pivot))
        {
            throw new ArgumentException($"The pivot {pivot} must be a main currency of the table.", nameof(pivot));
        }

        _byPair = [];
        foreach (var rate in rates)
        {
            if (!IsMainCurrency(rate.Base) || !IsMainCurrency(rate.Quote))
            {
                throw new ArgumentException($"The rate {rate} must be between main currencies of the table.", nameof(rates));
            }

            if (_byPair.ContainsKey((rate.Quote, rate.Base)) || !_byPair.TryAdd((rate.Base, rate.Quote), rate))
            {
                throw new ArgumentException($"Two rates for {rate.Base}/{rate.Quote}.", nameof(rates));
            }
        }

        Pivot = pivot;
        Rates = new ReadOnlyCollection<ExchangeRate>([.. rates]);
    }

    /// <summary>Currency used for a pair without rate.</summary>
    public Currency Pivot { get; }

    /// <summary>The rates, in the order given.</summary>
    public IReadOnlyList<ExchangeRate> Rates { get; }

    /// <summary>
    /// <paramref name="money"/> converted to <paramref name="target"/>, unrounded; false when a currency is unknown or no
    /// rate, direct, inverted or through the pivot, links them.
    /// </summary>
    public bool TryConvert(Money money, Currency target, out Money converted)
    {
        converted = money;
        if (!_currencies.TryGet(money.Currency, out var sourceDefinition) || !_currencies.TryGet(target, out var targetDefinition))
        {
            return false;
        }

        var source = new Money(money.Amount * sourceDefinition.ToSettlement, sourceDefinition.SettlementCurrency);
        if (!TryConvertMain(source, targetDefinition.SettlementCurrency, out var inTargetSettlement))
        {
            return false;
        }

        converted = new Money(inTargetSettlement.Amount / targetDefinition.ToSettlement, target);
        return true;
    }

    private bool TryConvertMain(Money money, Currency target, out Money converted)
    {
        converted = money;
        if (money.Currency == target)
        {
            return true;
        }

        if (TryFindRate(money.Currency, target, out var direct))
        {
            converted = direct.Convert(money);
            return true;
        }

        if (!TryFindRate(money.Currency, Pivot, out var toPivot))
        {
            return false;
        }

        if (!TryFindRate(Pivot, target, out var fromPivot))
        {
            return false;
        }

        converted = fromPivot.Convert(toPivot.Convert(money));
        return true;
    }

    private bool TryFindRate(Currency first, Currency second, out ExchangeRate rate)
        => _byPair.TryGetValue((first, second), out rate) || _byPair.TryGetValue((second, first), out rate);

    private bool IsMainCurrency(Currency currency)
        => _currencies.TryGet(currency, out var definition) && !definition.IsSubunit;
}
