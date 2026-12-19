namespace Njord.Domain.Calendars;

/// <summary>
/// A trading day whose schedule differs from the usual one of its day of the week: a holiday (closed), an early close,
/// or an exceptional session.
/// </summary>
public sealed record SpecialDay
{
    /// <summary>Creates a special day.</summary>
    /// <param name="date">The trading day.</param>
    /// <param name="schedule">Its schedule; <see cref="DaySchedule.Closed"/> for a holiday.</param>
    /// <param name="reason">Why it is special, e.g. <c>Christmas</c>.</param>
    public SpecialDay(DateOnly date, DaySchedule schedule, string reason)
    {
        Date = date;
        Schedule = Guard.NotNull(schedule);
        Reason = Guard.NotBlank(reason);
    }

    /// <summary>The trading day.</summary>
    public DateOnly Date { get; }

    /// <summary>Its schedule; closed for a holiday.</summary>
    public DaySchedule Schedule { get; }

    /// <summary>Why it is special.</summary>
    public string Reason { get; }

    /// <summary>A day the market is closed.</summary>
    public static SpecialDay Holiday(DateOnly date, string reason)
        => new(date, DaySchedule.Closed, reason);

    /// <summary>The day, e.g. <c>2026-12-24 Christmas Eve: 09:30-13:00</c>.</summary>
    public override string ToString()
        => $"{Date:yyyy-MM-dd} {Reason}: {Schedule}";
}
