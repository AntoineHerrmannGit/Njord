using Njord.Data.History;
using Njord.Domain.MarketData;

namespace Njord.Data.Tests;

/// <summary>Reads every day of a result of the history.</summary>
internal static class HistoryReading
{
    public static async Task<List<HistoryDay<TEvent>>> ReadDaysAsync<TEvent>(HistoryResult<TEvent> result)
        where TEvent : struct, IMarketDataEvent
    {
        var days = new List<HistoryDay<TEvent>>();
        await foreach (var day in result.Days.WithCancellation(TestContext.Current.CancellationToken))
        {
            days.Add(day);
        }

        return days;
    }

    public static async Task<List<TEvent>> ReadEventsAsync<TEvent>(HistoryResult<TEvent> result)
        where TEvent : struct, IMarketDataEvent
    {
        var days = await ReadDaysAsync(result);
        return days.SelectMany(day => day.Events.ToArray()).ToList();
    }
}
