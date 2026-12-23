using System.Globalization;
using Njord.Domain.Calendars;

namespace Njord.Reference.MarketRules;

/// <summary>Turns the settings of a calendar into a <see cref="TradingCalendar"/>.</summary>
internal static class CalendarBuilder
{
    /// <exception cref="ArgumentException">A setting is missing or cannot be read; the message names it.</exception>
    public static TradingCalendar Build(string name, CalendarSettings settings)
    {
        if (settings.TimeZone is null || settings.Sessions.Count == 0)
        {
            throw new ArgumentException("TimeZone and Sessions are needed.", nameof(settings));
        }

        var weekday = new DaySchedule(settings.Sessions.Select(ReadSession).ToList());
        var specialDays = new List<SpecialDay>();
        foreach (var (day, reason) in settings.Holidays)
        {
            specialDays.Add(SpecialDay.Holiday(ReadDay(day), reason));
        }

        foreach (var (day, close) in settings.EarlyCloses)
        {
            specialDays.Add(new SpecialDay(ReadDay(day), CloseAt(weekday, ReadTime(close)), "Early close"));
        }

        return new TradingCalendar(name, settings.TimeZone, WeeklySchedule.Weekdays(weekday), specialDays);
    }

    /// <summary>The sessions of <paramref name="usual"/> that open before <paramref name="close"/>, none lasting beyond it.</summary>
    private static DaySchedule CloseAt(DaySchedule usual, TimeOnly close)
    {
        var sessions = new List<TradingSession>();
        foreach (var session in usual.Sessions)
        {
            if (session.OpenFromMidnight < close.ToTimeSpan())
            {
                var end = session.Close < close ? session.Close : close;
                sessions.Add(new TradingSession(session.Open, end, session.OpensPreviousDay));
            }
        }

        return new DaySchedule(sessions);
    }

    private static TradingSession ReadSession(string text)
    {
        if (!TradingSession.TryParse(text, out var session))
        {
            throw new ArgumentException($"'{text}' is not a session, such as 09:30-16:00 or 17:00(-1)-16:00.", nameof(text));
        }

        return session;
    }

    private static DateOnly ReadDay(string text)
    {
        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            throw new ArgumentException($"'{text}' is not a day, such as 2026-12-25.", nameof(text));
        }

        return day;
    }

    private static TimeOnly ReadTime(string text)
    {
        if (!TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            throw new ArgumentException($"'{text}' is not a time, such as 13:00.", nameof(text));
        }

        return time;
    }
}
