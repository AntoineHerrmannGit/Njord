using System.Globalization;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Reference.MarketRules;

/// <summary>
/// Gives the full definition of an instrument, as an engine needs it to trade: its identity comes from the reference,
/// its terms from its symbol, its trading rules from the configuration of its market. The rules are those of today, also
/// for the past. An index is defined without trading rules: it is a signal or an underlying, never traded.
/// </summary>
public sealed class InstrumentDefinitionReader
{
    private readonly InstrumentReference _reference;
    private readonly MarketRuleBook _rules;

    internal InstrumentDefinitionReader(InstrumentReference reference, MarketRuleBook rules)
    {
        _reference = reference;
        _rules = rules;
    }

    /// <summary>The definition of the instrument <paramref name="symbol"/> designated on <paramref name="day"/>.</summary>
    /// <exception cref="InvalidOperationException">The configuration of the markets is contradictory or cannot be read.</exception>
    public async Task<InstrumentDefinition> ReadAsync(NjordSymbol symbol, DateOnly day, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var lookup = await _reference.LookUpAsync(symbol, day, cancellationToken).ConfigureAwait(false);
        if (lookup.Entry is null)
        {
            return InstrumentDefinition.Refused(lookup.Rejection!);
        }

        var rule = _rules.Find(symbol);
        if (rule is null)
        {
            return InstrumentDefinition.Refused($"No market rule covers {symbol}: add one to Njord:Reference:MarketRules.");
        }

        var missing = MissingSettings(symbol.Class, rule);
        if (missing.Count > 0)
        {
            return InstrumentDefinition.Refused($"The market rules of {symbol} do not give: {string.Join(", ", missing)}.");
        }

        var (underlying, rejection) = await FindUnderlyingAsync(symbol, rule, day, cancellationToken).ConfigureAwait(false);
        if (rejection is not null)
        {
            return InstrumentDefinition.Refused(rejection);
        }

        var lastTradingDay = InstrumentPeriods.LastDayAtProviders(lookup.Entry);
        if (symbol.Class == NjordSymbolClass.Future && lastTradingDay is null)
        {
            return InstrumentDefinition.Refused($"The last trading day of {symbol} is unknown: import it from a provider.");
        }

        try
        {
            return InstrumentDefinition.Of(Define(lookup.Entry, symbol, rule, underlying, lastTradingDay));
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException($"The market rules of {symbol} cannot be read: {exception.Message}", exception);
        }
    }

    /// <summary>The settings an instrument of <paramref name="symbolClass"/> needs and <paramref name="rule"/> lacks.</summary>
    private static List<string> MissingSettings(NjordSymbolClass symbolClass, MarketRuleSettings rule)
    {
        var isTraded = symbolClass != NjordSymbolClass.Index;
        var isDerivative = symbolClass == NjordSymbolClass.Future || symbolClass == NjordSymbolClass.Option;
        (string Name, bool IsMissing)[] settings =
        [
            (nameof(rule.Venue), rule.Venue is null),
            (nameof(rule.Currency), rule.Currency is null && symbolClass != NjordSymbolClass.Fx),
            (nameof(rule.Ticks), rule.Ticks.Count == 0 && isTraded),
            (nameof(rule.Lot), rule.Lot is null && isTraded),
            (nameof(rule.Multiplier), rule.Multiplier is null && isTraded),
            (nameof(rule.Calendar), rule.Calendar is null && isTraded),
            (nameof(rule.Settlement), rule.Settlement is null && isDerivative),
            (nameof(rule.Exercise), rule.Exercise is null && symbolClass == NjordSymbolClass.Option),
        ];
        return settings.Where(setting => setting.IsMissing).Select(setting => setting.Name).ToList();
    }

    #region Underlying

    /// <summary>
    /// The underlying of a future or an option, or why it is not known; neither for another class, nor for a future
    /// whose rule names none, such as crude oil.
    /// </summary>
    private async Task<(InstrumentId? Underlying, string? Rejection)> FindUnderlyingAsync(
        NjordSymbol symbol, MarketRuleSettings rule, DateOnly day, CancellationToken cancellationToken)
    {
        var candidates = UnderlyingSymbols(symbol, rule);
        foreach (var candidate in candidates)
        {
            var id = await _reference.ResolveAsync(NjordSymbol.Parse(candidate), day, cancellationToken).ConfigureAwait(false);
            if (id is not null)
            {
                return (id, null);
            }
        }

        if (candidates.Count > 0)
        {
            return (null, $"The underlying of {symbol} is not in the instrument reference: import {string.Join(" or ", candidates)} first.");
        }

        return symbol.Class == NjordSymbolClass.Option
            ? (null, $"The market rules of {symbol} do not give: {nameof(rule.Underlying)}.")
            : (null, null);
    }

    private static List<string> UnderlyingSymbols(NjordSymbol symbol, MarketRuleSettings rule)
    {
        if (symbol.Class != NjordSymbolClass.Future && symbol.Class != NjordSymbolClass.Option)
        {
            return [];
        }

        if (rule.Underlying is not null)
        {
            return [rule.Underlying];
        }

        if (symbol.Class == NjordSymbolClass.Option)
        {
            var root = OptionCode.Of(symbol).Root;
            if (NjordSymbol.TryParse($"EQ:{root}", out var share))
            {
                return [share.Text, $"ETF:{root}"];
            }
        }

        return [];
    }

    #endregion

    #region Definition

    private Instrument Define(InstrumentEntry entry, NjordSymbol symbol, MarketRuleSettings rule, InstrumentId? underlying, DateOnly? lastTradingDay)
    {
        var terms = TermsOf(symbol, rule, underlying, lastTradingDay);
        var currency = terms is FxTerms pair ? pair.QuoteCurrency : new Currency(rule.Currency!);
        TradingRules? trading = null;
        if (symbol.Class != NjordSymbolClass.Index)
        {
            trading = new TradingRules(TicksOf(rule), Quantity.FromDecimal(rule.Lot!.Value), rule.Multiplier!.Value, _rules.CalendarOf(rule.Calendar!));
        }

        return new Instrument(entry.Id, entry.Name, new Venue(rule.Venue!), currency, QuoteConvention.Price, ListingOf(entry), trading, terms);
    }

    private static InstrumentTerms TermsOf(NjordSymbol symbol, MarketRuleSettings rule, InstrumentId? underlying, DateOnly? lastTradingDay)
    {
        switch (symbol.Class)
        {
            case NjordSymbolClass.Index:
                return new IndexTerms(IndexReturnType.PriceReturn);
            case NjordSymbolClass.Equity:
                return new EquityTerms(EquityKind.CommonStock);
            case NjordSymbolClass.Etf:
                return new EquityTerms(EquityKind.Etf);
            case NjordSymbolClass.Fx:
                var pair = symbol.Text[^6..];
                return new FxTerms(new Currency(pair[..3]), new Currency(pair[3..]));
            case NjordSymbolClass.Future:
                var future = FutureCode.Of(symbol);
                return new FutureTerms(
                    future.Product, new ContractMonth(future.Year, future.Month), lastTradingDay!.Value, rule.Settlement!.Value, underlying);
            case NjordSymbolClass.Option:
                var option = OptionCode.Of(symbol);
                return new OptionTerms(
                    underlying!.Value, option.IsCall ? OptionRight.Call : OptionRight.Put, Price.FromDecimal(option.Strike),
                    rule.Exercise!.Value, option.Expiry, rule.Settlement!.Value);
            default:
                throw new ArgumentOutOfRangeException(nameof(symbol), symbol.Class, "Unknown class of symbol.");
        }
    }

    private static TickTable TicksOf(MarketRuleSettings rule)
    {
        var bands = new List<TickBand>();
        foreach (var (from, tick) in rule.Ticks)
        {
            if (!decimal.TryParse(from, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var threshold))
            {
                throw new ArgumentException($"'{from}' is not a price from which a tick applies.", nameof(rule));
            }

            bands.Add(new TickBand(Price.FromDecimal(threshold), new TickSize(Price.FromDecimal(tick))));
        }

        if (bands.Count == 1 && bands[0].From == Price.Zero)
        {
            return TickTable.Constant(bands[0].Tick);
        }

        var ordered = bands.OrderBy(band => band.From).ToList();
        var code = string.Join('-', ordered.Select(band => $"{band.Tick.Increment}@{band.From}"));
        return new TickTable($"TICK-{code}", ordered);
    }

    /// <summary>From the first Njord symbol of the instrument until its last one ended.</summary>
    private static ValidityPeriod ListingOf(InstrumentEntry entry)
    {
        var symbols = entry.Identifiers
            .Where(mapping => mapping.Identifier.Scheme == IdentifierScheme.Njord)
            .Select(mapping => mapping.Validity)
            .ToList();
        var from = symbols.Min(period => period.From);
        if (symbols.Any(period => period.IsOpen))
        {
            return ValidityPeriod.Since(from);
        }

        return new ValidityPeriod(from, symbols.Max(period => period.Until!.Value));
    }

    #endregion
}
