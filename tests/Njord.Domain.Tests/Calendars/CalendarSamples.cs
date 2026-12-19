using Njord.Domain.Calendars;
using Njord.Domain.Time;

namespace Njord.Domain.Tests.Calendars;

/// <summary>Sample trading calendars for tests; 2026-12-18 is a Friday.</summary>
internal static class CalendarSamples
{
    public static readonly DateOnly Friday = new(2026, 12, 18);
    public static readonly DateOnly Monday = new(2026, 12, 21);
    public static readonly DateOnly ChristmasEve = new(2026, 12, 24);
    public static readonly DateOnly Christmas = new(2026, 12, 25);

    /// <summary>New York equities: 09:30-16:00, early close on Christmas Eve, closed on Christmas.</summary>
    public static TradingCalendar NewYork()
        => new(
            "XNYS",
            "America/New_York",
            WeeklySchedule.Weekdays(DaySchedule.OneSession(Local(9, 30), Local(16, 0))),
            [
                new SpecialDay(ChristmasEve, DaySchedule.OneSession(Local(9, 30), Local(13, 0)), "Christmas Eve"),
                SpecialDay.Holiday(Christmas, "Christmas"),
            ]);

    /// <summary>Chicago equity futures: from 17:00 the day before to 16:00, closed on Christmas.</summary>
    public static TradingCalendar ChicagoFutures()
        => new(
            "CME-EQUITY",
            "America/Chicago",
            WeeklySchedule.Weekdays(DaySchedule.OneSession(Local(17, 0), Local(16, 0), opensPreviousDay: true)),
            [SpecialDay.Holiday(Christmas, "Christmas")]);

    /// <summary>Tokyo equities: a morning and an afternoon session around a lunch break, no daylight saving time.</summary>
    public static TradingCalendar Tokyo()
        => new(
            "XTKS",
            "Asia/Tokyo",
            WeeklySchedule.Weekdays(new DaySchedule(
            [
                new TradingSession(Local(9, 0), Local(11, 30)),
                new TradingSession(Local(12, 30), Local(15, 30)),
            ])),
            []);

    public static TimeOnly Local(int hour, int minute)
        => new(hour, minute);

    public static Timestamp Utc(int year, int month, int day, int hour, int minute)
        => Timestamp.FromDateTime(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc));
}
