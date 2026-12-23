using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Engine.Instruments;

namespace Njord.Backtest.Preparation;

/// <summary>
/// Finds what would make a backtest fail halfway or give a wrong value: everything is told at once, before it starts.
/// </summary>
internal sealed class DefinitionChecker
{
    private readonly BacktestDefinition _definition;
    private readonly TradableUniverse _universe;
    private readonly CurrencyTable _currencies;
    private readonly List<string> _problems = [];

    /// <summary>Creates a checker of <paramref name="definition"/>, whose instruments were compiled in <paramref name="universe"/>.</summary>
    public DefinitionChecker(BacktestDefinition definition, TradableUniverse universe, CurrencyTable currencies)
    {
        _definition = definition;
        _universe = universe;
        _currencies = currencies;
    }

    /// <summary>What is wrong, in plain words; empty when the backtest can be prepared.</summary>
    public IReadOnlyList<string> FindProblems(IReadOnlyList<CorporateAction> corporateActions)
    {
        CheckInstruments();
        CheckSeries();
        CheckUnderlyings();
        CheckCurrencies();
        CheckReceivedShares(corporateActions);
        return _problems;
    }

    #region Instruments and series

    private void CheckInstruments()
    {
        foreach (var rejection in _universe.Rejections)
        {
            var isOnlyWatched = _definition.Instruments.Any(
                instrument => instrument.Id == rejection.Instrument && instrument.AssetClass == AssetClass.Index);
            if (!isOnlyWatched)
            {
                _problems.Add($"{rejection.InstrumentName} cannot be traded: {rejection.Message}");
            }
        }

        foreach (var instrument in _definition.Instruments)
        {
            if (InstrumentLife.Within(instrument, _definition.Days) is null)
            {
                _problems.Add($"{instrument.Name} did not exist from {_definition.Days.First:yyyy-MM-dd} to {_definition.Days.Last:yyyy-MM-dd}.");
            }

            if (IsTraded(instrument.Id) && !_definition.Commissions.ContainsKey(instrument.Id))
            {
                _problems.Add($"{instrument.Name} has no commission schedule: say so if it is free.");
            }
        }
    }

    private void CheckSeries()
    {
        foreach (var instrument in _definition.Instruments)
        {
            if (!_definition.PriceSeries.TryGetValue(instrument.Id, out var series))
            {
                _problems.Add($"No series gives the price of {instrument.Name}.");
            }
            else if (series.Instrument != instrument.Id)
            {
                _problems.Add($"The series {series} cannot give the price of {instrument.Name}.");
            }
        }

        var known = _definition.Instruments.Select(instrument => instrument.Id).ToHashSet();
        var all = _definition.PriceSeries.Values.Concat(_definition.WatchedSeries).Distinct().ToList();
        foreach (var series in all.Where(series => !known.Contains(series.Instrument)))
        {
            _problems.Add($"The series {series} is about an instrument that is not in the backtest.");
        }

        foreach (var sameData in all.GroupBy(series => (series.Instrument, series.Type)).Where(group => group.Count() > 1))
        {
            _problems.Add($"Two sources give the same data: {string.Join(" and ", sameData)}.");
        }
    }

    #endregion

    #region Derivatives, currencies and corporate actions

    private void CheckUnderlyings()
    {
        foreach (var instrument in _definition.Instruments)
        {
            if (instrument.Terms is not OptionTerms option)
            {
                continue;
            }

            var underlying = _definition.Instruments.FirstOrDefault(candidate => candidate.Id == option.Underlying);
            if (underlying is null)
            {
                _problems.Add($"{instrument.Name} is settled on {option.Underlying}: add it to the backtest.");
            }
            else if (option.Settlement == SettlementMethod.Physical && !IsTraded(underlying.Id))
            {
                _problems.Add($"{instrument.Name} delivers {underlying.Name}, which cannot be traded.");
            }
            else if (option.Settlement == SettlementMethod.Physical && underlying.Currency != instrument.Currency)
            {
                _problems.Add($"{instrument.Name} delivers {underlying.Name}, which is in another currency.");
            }
        }
    }

    /// <summary>Checks that every amount can be valued, with the currency pairs of the backtest, whatever their rates.</summary>
    private void CheckCurrencies()
    {
        var target = _definition.InitialCash.Currency;
        if (!_currencies.TryGet(target, out _))
        {
            _problems.Add($"The currency {target} of the initial cash is unknown.");
            return;
        }

        var pairs = new Dictionary<(Currency, Currency), ExchangeRate>();
        foreach (var pair in _definition.Instruments.Select(instrument => instrument.Terms).OfType<FxTerms>())
        {
            pairs.Remove((pair.QuoteCurrency, pair.BaseCurrency));
            pairs[(pair.BaseCurrency, pair.QuoteCurrency)] = new ExchangeRate(pair.BaseCurrency, pair.QuoteCurrency, 1m);
        }

        var rates = new ExchangeRateTable(_currencies, new Currency("USD"), pairs.Values.ToList());
        foreach (var currency in _definition.Instruments.Where(instrument => IsTraded(instrument.Id)).Select(instrument => instrument.Currency).Distinct())
        {
            if (!rates.TryConvert(new Money(1m, currency), target, out _))
            {
                _problems.Add($"Amounts in {currency} cannot be valued in {target}: add a currency pair that links them.");
            }
        }
    }

    private void CheckReceivedShares(IReadOnlyList<CorporateAction> corporateActions)
    {
        foreach (var action in corporateActions)
        {
            InstrumentId? received = action switch
            {
                SpinOff spinOff => spinOff.Received,
                RightsIssue rightsIssue => rightsIssue.Rights,
                _ => null,
            };
            if (received is not null && !IsTraded(received.Value))
            {
                _problems.Add($"{action} delivers an instrument that the backtest does not trade: add it.");
            }
        }
    }

    #endregion

    private bool IsTraded(InstrumentId instrument)
        => _universe.Specs.TryGetSlot(instrument, out _);
}
