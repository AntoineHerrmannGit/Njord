using System.Collections.ObjectModel;
using Njord.Domain.Time;

namespace Njord.Domain.Calendars;

/// <summary>
/// When a market trades: the usual sessions of each day of the week, in the local time of a time zone, and a dated list
/// of special days (holidays, early closes). Shared by the instruments that trade on the same hours, e.g. the equities
/// of a venue, or one family of futures. Off the hot path: the sessions of a period are compiled into a
/// <see cref="TradingSessionSet"/>.
/// </summary>
/// <remarks>
/// Local times are converted with the IANA time zone database of the operating system. A local time skipped or repeated
/// by a daylight saving change is read with the standard offset of the zone, so a conversion never fails.
/// </remarks>
public sealed record TradingCalendar
{
    private readonly Dictionary<DateOnly, SpecialDay> _specialDaysByDate;

    /// <summary>Creates a calendar.</summary>
    /// <param name="code">Name of the calendar, e.g. <c>XNYS</c> or <c>CME-EQUITY</c>.</param>
    /// <param name="timeZoneId">IANA time zone of the session times, e.g. <c>America/New_York</c>.</param>
    /// <param name="weekly">Usual schedule of each day of the week.</param>
    /// <param name="specialDays">Holidays and other special days; one at most per date.</param>
    /// <exception cref="ArgumentException">The time zone is unknown, or two special days share a date.</exception>
    public TradingCalendar(string code, string timeZoneId, WeeklySchedule weekly, IReadOnlyList<SpecialDay> specialDays)
    {
        Code = Guard.Code(code);
        TimeZoneId = Guard.Code(timeZoneId);
        TimeZone = FindTimeZone(timeZoneId);
        Weekly = Guard.NotNull(weekly);
        ArgumentNullException.ThrowIfNull(specialDays);

        _specialDaysByDate = [];
        foreach (var specialDay in specialDays)
        {
            ArgumentNullException.ThrowIfNull(specialDay, nameof(specialDays));
            if (!_specialDaysByDate.TryAdd(specialDay.Date, specialDay))
            {
                throw new ArgumentException($"Two special days on {specialDay.Date:yyyy-MM-dd}.", nameof(specialDays));
            }
        }

        SpecialDays = new ReadOnlyCollection<SpecialDay>([.. specialDays.OrderBy(day => day.Date)]);
    }

    /// <summary>Name of the calendar.</summary>
    public string Code { get; }

    /// <summary>IANA time zone of the session times.</summary>
    public string TimeZoneId { get; }

    /// <summary>Usual schedule of each day of the week.</summary>
    public WeeklySchedule Weekly { get; }

    /// <summary>Holidays and other special days, by date.</summary>
    public IReadOnlyList<SpecialDay> SpecialDays { get; }

    private TimeZoneInfo TimeZone { get; }

    #region Trading days

    /// <summary>The schedule of <paramref name="tradingDay"/>: its special schedule, or the usual one of its day of the week.</summary>
    public DaySchedule ScheduleOn(DateOnly tradingDay)
    {
        if (_specialDaysByDate.TryGetValue(tradingDay, out var specialDay))
        {
            return specialDay.Schedule;
        }

        return Weekly.On(tradingDay.DayOfWeek);
    }

    /// <summary>True when the market has at least one session on <paramref name="date"/>.</summary>
    public bool IsTradingDay(DateOnly date)
        => ScheduleOn(date).IsTradingDay;

    /// <summary>The first trading day after <paramref name="date"/>.</summary>
    public DateOnly NextTradingDay(DateOnly date)
    {
        // Ends: the week has a trading day and the special days are finite.
        var next = date.AddDays(1);
        while (!IsTradingDay(next))
        {
            next = next.AddDays(1);
        }

        return next;
    }

    /// <summary>The last trading day before <paramref name="date"/>.</summary>
    public DateOnly PreviousTradingDay(DateOnly date)
    {
        var previous = date.AddDays(-1);
        while (!IsTradingDay(previous))
        {
            previous = previous.AddDays(-1);
        }

        return previous;
    }

    /// <summary><paramref name="date"/> when it is a trading day, otherwise the last trading day before it.</summary>
    public DateOnly TradingDayOnOrBefore(DateOnly date)
        => IsTradingDay(date) ? date : PreviousTradingDay(date);

    #endregion

    #region Session times

    /// <summary>The sessions of <paramref name="tradingDay"/>, in UTC; empty on a closed day.</summary>
    public IReadOnlyList<SessionWindow> SessionsOn(DateOnly tradingDay)
    {
        var sessions = ScheduleOn(tradingDay).Sessions;
        var windows = new SessionWindow[sessions.Count];
        for (var index = 0; index < sessions.Count; index++)
        {
            var session = sessions[index];
            var openingDay = session.OpensPreviousDay ? tradingDay.AddDays(-1) : tradingDay;
            windows[index] = new SessionWindow(ToUtc(openingDay, session.Open), ToUtc(tradingDay, session.Close));
        }

        return windows;
    }

    /// <summary>The instant <paramref name="date"/> starts on the clocks of the market, trading day or not.</summary>
    public Timestamp MidnightOf(DateOnly date)
        => ToUtc(date, TimeOnly.MinValue);

    /// <summary>The closing instant of the last session of <paramref name="tradingDay"/>; null on a closed day.</summary>
    public Timestamp? CloseOn(DateOnly tradingDay)
    {
        var sessions = SessionsOn(tradingDay);
        if (sessions.Count == 0)
        {
            return null;
        }

        return sessions[^1].Close;
    }

    /// <summary>
    /// The sessions of every trading day from <paramref name="firstTradingDay"/> to <paramref name="lastTradingDay"/>
    /// included, in UTC, in chronological order; sessions that touch or overlap are merged.
    /// </summary>
    public IReadOnlyList<SessionWindow> SessionsBetween(DateOnly firstTradingDay, DateOnly lastTradingDay)
    {
        var merged = new List<SessionWindow>();
        for (var day = firstTradingDay; day <= lastTradingDay; day = day.AddDays(1))
        {
            foreach (var window in SessionsOn(day))
            {
                if (merged.Count > 0 && window.Open <= merged[^1].Close)
                {
                    var last = merged[^1];
                    var close = window.Close > last.Close ? window.Close : last.Close;
                    merged[^1] = new SessionWindow(last.Open, close);
                }
                else
                {
                    merged.Add(window);
                }
            }
        }

        return merged;
    }

    /// <summary>
    /// The closing instant of every trading day from <paramref name="firstTradingDay"/> to
    /// <paramref name="lastTradingDay"/> included, in chronological order, even when the next session follows at once.
    /// </summary>
    public IReadOnlyList<Timestamp> DayClosesBetween(DateOnly firstTradingDay, DateOnly lastTradingDay)
    {
        var closes = new List<Timestamp>();
        for (var day = firstTradingDay; day <= lastTradingDay; day = day.AddDays(1))
        {
            var close = CloseOn(day);
            if (close is not null)
            {
                closes.Add(close.Value);
            }
        }

        return closes;
    }

    /// <summary>True when the market is in session at <paramref name="time"/>.</summary>
    public bool IsOpenAt(Timestamp time)
    {
        // A session belongs to the local day it closes on, or opens the evening before it.
        var localDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(time.ToDateTime(), TimeZone));
        return SessionsOn(localDay).Any(window => window.Contains(time))
            || SessionsOn(localDay.AddDays(1)).Any(window => window.Contains(time));
    }

    #endregion

    /// <summary>Two calendars are equal when they have the same code, time zone, weekly schedule and special days.</summary>
    public bool Equals(TradingCalendar? other)
        => other is not null
            && Code == other.Code
            && TimeZoneId == other.TimeZoneId
            && Weekly.Equals(other.Weekly)
            && SpecialDays.SequenceEqual(other.SpecialDays);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(Code, TimeZoneId, Weekly, SpecialDays.Count);

    /// <summary>The calendar, e.g. <c>XNYS (America/New_York)</c>.</summary>
    public override string ToString()
        => $"{Code} ({TimeZoneId})";

    private Timestamp ToUtc(DateOnly day, TimeOnly localTime)
    {
        var local = day.ToDateTime(localTime, DateTimeKind.Unspecified);
        var offset = TimeZone.GetUtcOffset(local);
        return Timestamp.FromDateTime(new DateTimeOffset(local, offset).UtcDateTime);
    }

    private static TimeZoneInfo FindTimeZone(string timeZoneId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException exception)
        {
            throw new ArgumentException($"Unknown time zone '{timeZoneId}'.", nameof(timeZoneId), exception);
        }
        catch (InvalidTimeZoneException exception)
        {
            throw new ArgumentException($"Invalid time zone '{timeZoneId}'.", nameof(timeZoneId), exception);
        }
    }
}
