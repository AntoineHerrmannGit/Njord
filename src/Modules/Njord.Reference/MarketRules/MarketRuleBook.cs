using System.Collections.Concurrent;
using System.IO.Enumeration;
using Microsoft.Extensions.Options;
using Njord.Domain.Calendars;
using Njord.Domain.Instruments;

namespace Njord.Reference.MarketRules;

/// <summary>Finds the rules of an instrument among those configured, and the calendars they name.</summary>
internal sealed class MarketRuleBook
{
    private const string Section = "Njord:Reference";

    private readonly IOptions<MarketRuleOptions> _options;
    private readonly ConcurrentDictionary<string, TradingCalendar> _calendars = new(StringComparer.Ordinal);

    public MarketRuleBook(IOptions<MarketRuleOptions> options)
    {
        _options = options;
    }

    /// <summary>
    /// The rules of <paramref name="symbol"/>: each setting from the most precise rule that gives it, null or empty when
    /// none does. Null when no rule covers the symbol.
    /// </summary>
    /// <exception cref="InvalidOperationException">Two rules cover the symbol equally precisely: neither wins.</exception>
    public MarketRuleSettings? Find(NjordSymbol symbol)
    {
        var matches = new List<(string Name, int Precision, MarketRuleSettings Rule)>();
        foreach (var (name, rule) in _options.Value.MarketRules)
        {
            var patterns = rule.Symbols.Where(pattern => FileSystemName.MatchesSimpleExpression(pattern, symbol.Text, ignoreCase: false)).ToList();
            if (patterns.Count > 0)
            {
                matches.Add((name, patterns.Max(PrecisionOf), rule));
            }
        }

        if (matches.Count == 0)
        {
            return null;
        }

        var ordered = matches.OrderByDescending(match => match.Precision).ToList();
        for (var index = 1; index < ordered.Count; index++)
        {
            if (ordered[index].Precision == ordered[index - 1].Precision)
            {
                throw new InvalidOperationException(
                    $"The rules {Section}:MarketRules:{ordered[index - 1].Name} and {ordered[index].Name} cover {symbol} equally precisely: make one more precise.");
            }
        }

        return Merge(ordered.Select(match => match.Rule).ToList());
    }

    /// <summary>The calendar <paramref name="name"/>, built once.</summary>
    /// <exception cref="InvalidOperationException">The configuration has no such calendar, or it cannot be read.</exception>
    public TradingCalendar CalendarOf(string name)
        => _calendars.GetOrAdd(name, BuildCalendar);

    private static int PrecisionOf(string pattern)
        => pattern.Count(character => character != '*');

    /// <summary>One rule from <paramref name="rules"/>, the most precise first.</summary>
    private static MarketRuleSettings Merge(List<MarketRuleSettings> rules)
    {
        var merged = new MarketRuleSettings
        {
            Venue = rules.Select(rule => rule.Venue).FirstOrDefault(venue => venue is not null),
            Currency = rules.Select(rule => rule.Currency).FirstOrDefault(currency => currency is not null),
            Lot = rules.Select(rule => rule.Lot).FirstOrDefault(lot => lot is not null),
            Multiplier = rules.Select(rule => rule.Multiplier).FirstOrDefault(multiplier => multiplier is not null),
            Calendar = rules.Select(rule => rule.Calendar).FirstOrDefault(calendar => calendar is not null),
            Settlement = rules.Select(rule => rule.Settlement).FirstOrDefault(settlement => settlement is not null),
            Exercise = rules.Select(rule => rule.Exercise).FirstOrDefault(exercise => exercise is not null),
            Underlying = rules.Select(rule => rule.Underlying).FirstOrDefault(underlying => underlying is not null),
        };
        var withTicks = rules.FirstOrDefault(rule => rule.Ticks.Count > 0);
        if (withTicks is not null)
        {
            foreach (var (from, tick) in withTicks.Ticks)
            {
                merged.Ticks.Add(from, tick);
            }
        }

        return merged;
    }

    private TradingCalendar BuildCalendar(string name)
    {
        if (!_options.Value.Calendars.TryGetValue(name, out var settings))
        {
            throw new InvalidOperationException($"The configuration has no calendar {Section}:Calendars:{name}.");
        }

        try
        {
            return CalendarBuilder.Build(name, settings);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException($"The calendar {Section}:Calendars:{name} cannot be read: {exception.Message}", exception);
        }
    }
}
