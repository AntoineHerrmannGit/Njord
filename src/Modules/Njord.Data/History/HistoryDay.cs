using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.History;

/// <summary>
/// One version of one UTC day of a series: its events in time order, where they come from, and whether the day is
/// complete. A complete day never changes; a correction of the source is a new version, retrieved later.
/// </summary>
/// <typeparam name="TEvent">Type of the events, matching the type of the series.</typeparam>
public sealed class HistoryDay<TEvent>
    where TEvent : struct, IMarketDataEvent
{
    /// <summary>Creates a day, after checking its events.</summary>
    /// <exception cref="ArgumentException">
    /// <typeparamref name="TEvent"/> does not match the type of the series, the provenance names another source, or
    /// an event is about another instrument, falls outside the day, or is out of time order.
    /// </exception>
    public HistoryDay(SeriesKey series, DateOnly day, DataProvenance provenance, bool isComplete, ReadOnlyMemory<TEvent> events)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        if (KindOf(typeof(TEvent)) != series.Type.Kind)
        {
            throw new ArgumentException($"Events of type {typeof(TEvent).Name} cannot belong to {series}.", nameof(events));
        }

        if (provenance.Source != series.Source)
        {
            throw new ArgumentException($"Data from {provenance.Source} cannot belong to {series}.", nameof(provenance));
        }

        CheckEvents(series, day, events.Span);
        Series = series;
        Day = day;
        Provenance = provenance;
        IsComplete = isComplete;
        Events = events;
    }

    private HistoryDay(HistoryDay<TEvent> whole, ReadOnlyMemory<TEvent> events)
    {
        Series = whole.Series;
        Day = whole.Day;
        Provenance = whole.Provenance;
        IsComplete = whole.IsComplete;
        Events = events;
    }

    /// <summary>The series.</summary>
    public SeriesKey Series { get; }

    /// <summary>The UTC day.</summary>
    public DateOnly Day { get; }

    /// <summary>Where the events come from, and when they were retrieved: the instant this version became known.</summary>
    public DataProvenance Provenance { get; }

    /// <summary>False while the source may still add to the day, e.g. today.</summary>
    public bool IsComplete { get; }

    /// <summary>The events, in time order; empty when nothing happened that day.</summary>
    public ReadOnlyMemory<TEvent> Events { get; }

    #region Adjusting for corporate actions

    /// <summary>The same day with <paramref name="adjusted"/> in place of its events, one for one, for a reading only.</summary>
    internal HistoryDay<TEvent> WithAdjusted(ReadOnlyMemory<TEvent> adjusted)
        => new(this, adjusted);

    #endregion

    #region Trimming to a period

    /// <summary>
    /// The same day, keeping only the events from <paramref name="from"/> included to <paramref name="until"/>
    /// excluded; the events are shared, not copied.
    /// </summary>
    public HistoryDay<TEvent> Within(Timestamp from, Timestamp until)
    {
        var span = Events.Span;
        var start = FirstAtOrAfter(span, from);
        var end = FirstAtOrAfter(span, until);
        if (end < start)
        {
            end = start;
        }

        return new HistoryDay<TEvent>(this, Events[start..end]);
    }

    private static int FirstAtOrAfter(ReadOnlySpan<TEvent> events, Timestamp time)
    {
        var low = 0;
        var high = events.Length;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (events[middle].EventTime < time)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    #endregion

    #region Checking the events

    private static void CheckEvents(SeriesKey series, DateOnly day, ReadOnlySpan<TEvent> events)
    {
        var dayStart = DayRange.StartOf(day);
        var dayEnd = DayRange.StartOf(day.AddDays(1));
        var previous = dayStart;
        for (var index = 0; index < events.Length; index++)
        {
            var current = events[index];
            if (current.Instrument != series.Instrument)
            {
                throw new ArgumentException($"Event {index} of {series} on {day} is about {current.Instrument}.", nameof(events));
            }

            if (current.EventTime < dayStart || current.EventTime >= dayEnd)
            {
                throw new ArgumentException($"Event {index} of {series} at {current.EventTime} is not on {day}.", nameof(events));
            }

            if (current.EventTime < previous)
            {
                throw new ArgumentException($"Event {index} of {series} on {day} is out of time order.", nameof(events));
            }

            if (current is Bar bar && bar.Period != series.Type.BarPeriod)
            {
                throw new ArgumentException($"Bar {index} of {series} on {day} lasts {bar.Period}.", nameof(events));
            }

            previous = current.EventTime;
        }
    }

    private static MarketDataKind KindOf(Type eventType)
    {
        if (eventType == typeof(Trade))
        {
            return MarketDataKind.Trades;
        }

        if (eventType == typeof(Quote))
        {
            return MarketDataKind.Quotes;
        }

        if (eventType == typeof(Bar))
        {
            return MarketDataKind.Bars;
        }

        throw new ArgumentException($"{eventType.Name} is not a type of market data the history keeps.", nameof(eventType));
    }

    #endregion
}
