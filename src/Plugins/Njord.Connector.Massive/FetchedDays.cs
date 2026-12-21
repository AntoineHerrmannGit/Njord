using Njord.Data.Sources;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive;

/// <summary>Cuts the events of a run of days into one fetched day each, empty days included.</summary>
internal static class FetchedDays
{
    /// <exception cref="InvalidDataException">An event is outside the days, or out of time order.</exception>
    public static List<FetchedDay<TEvent>> Split<TEvent>(DayRange days, IReadOnlyList<TEvent> events)
        where TEvent : struct, IMarketDataEvent
    {
        var eventsByDay = days.Days.ToDictionary(day => day, _ => new List<TEvent>());
        var previous = (Timestamp?)null;
        foreach (var marketEvent in events)
        {
            if (previous is not null && marketEvent.EventTime < previous.Value)
            {
                throw new InvalidDataException($"Massive returned an event at {marketEvent.EventTime} after one at {previous}.");
            }

            if (!eventsByDay.TryGetValue(DayRange.DayOf(marketEvent.EventTime), out var dayEvents))
            {
                throw new InvalidDataException($"Massive returned an event at {marketEvent.EventTime}, outside {days}.");
            }

            dayEvents.Add(marketEvent);
            previous = marketEvent.EventTime;
        }

        return days.Days.Select(day => new FetchedDay<TEvent>(day, eventsByDay[day].ToArray())).ToList();
    }
}
