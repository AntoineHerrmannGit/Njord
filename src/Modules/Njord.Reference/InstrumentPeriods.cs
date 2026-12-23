using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference;

/// <summary>
/// What an instrument was over a range of days: the days it existed, and the Njord symbols it had one after the other.
/// A history asked by its current symbol goes back under its former ones, joined on the days it was renamed.
/// </summary>
public static class InstrumentPeriods
{
    /// <summary>
    /// The days of <paramref name="days"/> on which <paramref name="entry"/> existed: from its first Njord symbol, until
    /// its last symbol or its last code of <paramref name="codes"/> ended, such as the last trading day of a future at
    /// its provider. Null when it existed on none of them.
    /// </summary>
    public static DayRange? LifeWithin(InstrumentEntry entry, DayRange days, IdentifierScheme codes)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var symbols = PeriodsOf(entry, IdentifierScheme.Njord);
        var first = DayRange.DayOf(symbols.Min(period => period.From));
        var last = Earliest(LastDayOf(symbols), LastDayOf(PeriodsOf(entry, codes)));
        return Intersect(days, first, last);
    }

    /// <summary>The Njord symbols <paramref name="entry"/> had over <paramref name="days"/>, in order, each with its days.</summary>
    public static IReadOnlyList<SymbolPeriod> SymbolsOver(InstrumentEntry entry, DayRange days)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var symbols = new List<SymbolPeriod>();
        var mappings = entry.Identifiers.Where(mapping => mapping.Identifier.Scheme == IdentifierScheme.Njord);
        foreach (var mapping in mappings.OrderBy(mapping => mapping.Validity.From))
        {
            var period = Intersect(days, DayRange.DayOf(mapping.Validity.From), LastDayOf(mapping.Validity));
            if (period is not null)
            {
                symbols.Add(new SymbolPeriod(NjordSymbol.Parse(mapping.Identifier.Value), period.Value));
            }
        }

        return symbols;
    }

    /// <summary>The last day of <paramref name="period"/>, included; null while it is open.</summary>
    public static DateOnly? LastDayOf(ValidityPeriod period)
    {
        if (period.Until is null)
        {
            return null;
        }

        var lastInstant = new Timestamp(period.Until.Value.Nanoseconds - 1);
        return DayRange.DayOf(lastInstant);
    }

    /// <summary>
    /// The last day <paramref name="entry"/> has a code at a provider, such as the last trading day of a future; the
    /// earliest when the providers differ, null while every code is open or when there is none.
    /// </summary>
    public static DateOnly? LastDayAtProviders(InstrumentEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        DateOnly? last = null;
        foreach (var scheme in entry.Identifiers.Select(mapping => mapping.Identifier.Scheme).Distinct())
        {
            if (scheme != IdentifierScheme.Njord)
            {
                last = Earliest(last, LastDayOf(PeriodsOf(entry, scheme)));
            }
        }

        return last;
    }

    private static List<ValidityPeriod> PeriodsOf(InstrumentEntry entry, IdentifierScheme scheme)
        => entry.Identifiers
            .Where(mapping => mapping.Identifier.Scheme == scheme)
            .Select(mapping => mapping.Validity)
            .ToList();

    /// <summary>The last day of the latest of <paramref name="periods"/>; null when one is open or there is none.</summary>
    private static DateOnly? LastDayOf(List<ValidityPeriod> periods)
    {
        if (periods.Any(period => period.IsOpen))
        {
            return null;
        }

        return periods.Max(LastDayOf);
    }

    private static DateOnly? Earliest(DateOnly? first, DateOnly? second)
    {
        if (first is null)
        {
            return second;
        }

        if (second is null)
        {
            return first;
        }

        return first < second ? first : second;
    }

    private static DayRange? Intersect(DayRange days, DateOnly first, DateOnly? last)
    {
        var start = days.First > first ? days.First : first;
        var end = last is not null && last < days.Last ? last.Value : days.Last;
        if (end < start)
        {
            return null;
        }

        return new DayRange(start, end);
    }
}
