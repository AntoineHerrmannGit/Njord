using Njord.Domain.Calendars;

namespace Njord.Engine.Instruments;

/// <summary>
/// Collects the trading calendars of a session while its instruments are compiled: equal calendars get the same
/// <see cref="TradingCalendarId"/>, so a calendar shared by many instruments is stored once in the
/// <see cref="TradingSessionSet"/>.
/// </summary>
public sealed class TradingCalendarCatalog
{
    private readonly Dictionary<TradingCalendar, TradingCalendarId> _ids = [];
    private readonly List<TradingCalendar> _calendars = [];

    /// <summary>
    /// The identifier of <paramref name="calendar"/>, registering it when it is new; <see cref="TradingCalendarId.Continuous"/>
    /// for an instrument without calendar.
    /// </summary>
    public TradingCalendarId Register(TradingCalendar? calendar)
    {
        if (calendar is null)
        {
            return TradingCalendarId.Continuous;
        }

        if (_ids.TryGetValue(calendar, out var id))
        {
            return id;
        }

        id = new TradingCalendarId(_calendars.Count);
        _ids.Add(calendar, id);
        _calendars.Add(calendar);
        return id;
    }

    /// <summary>
    /// The hot-path set of the registered calendars, with their sessions from <paramref name="firstTradingDay"/> to
    /// <paramref name="lastTradingDay"/> included.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="lastTradingDay"/> is before <paramref name="firstTradingDay"/>.</exception>
    public TradingSessionSet Build(DateOnly firstTradingDay, DateOnly lastTradingDay)
    {
        if (lastTradingDay < firstTradingDay)
        {
            throw new ArgumentException(
                $"The last trading day ({lastTradingDay:yyyy-MM-dd}) is before the first one ({firstTradingDay:yyyy-MM-dd}).",
                nameof(lastTradingDay));
        }

        var windows = _calendars.Select(calendar => calendar.SessionsBetween(firstTradingDay, lastTradingDay)).ToList();
        var dayCloses = _calendars.Select(calendar => calendar.DayClosesBetween(firstTradingDay, lastTradingDay)).ToList();
        return new TradingSessionSet(windows, dayCloses);
    }
}
