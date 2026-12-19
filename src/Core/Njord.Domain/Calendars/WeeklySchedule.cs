using System.Collections.ObjectModel;

namespace Njord.Domain.Calendars;

/// <summary>
/// The usual schedule of each day of the week, before holidays and special days. At least one day of the week trades.
/// </summary>
public sealed record WeeklySchedule
{
    private const int DaysPerWeek = 7;

    /// <summary>Creates a weekly schedule.</summary>
    /// <param name="days">The schedule of each day, indexed by <see cref="DayOfWeek"/> (Sunday first).</param>
    /// <exception cref="ArgumentException">Not seven days, or no trading day in the week.</exception>
    public WeeklySchedule(IReadOnlyList<DaySchedule> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        if (days.Count != DaysPerWeek)
        {
            throw new ArgumentException($"A week has seven days, got {days.Count}.", nameof(days));
        }

        foreach (var day in days)
        {
            ArgumentNullException.ThrowIfNull(day, nameof(days));
        }

        if (!days.Any(day => day.IsTradingDay))
        {
            throw new ArgumentException("A week needs at least one trading day.", nameof(days));
        }

        Days = new ReadOnlyCollection<DaySchedule>([.. days]);
    }

    /// <summary>The schedule of each day, indexed by <see cref="DayOfWeek"/> (Sunday first).</summary>
    public IReadOnlyList<DaySchedule> Days { get; }

    /// <summary>The same schedule from Monday to Friday, closed at the weekend.</summary>
    public static WeeklySchedule Weekdays(DaySchedule schedule)
    {
        var closed = DaySchedule.Closed;
        return new WeeklySchedule([closed, schedule, schedule, schedule, schedule, schedule, closed]);
    }

    /// <summary>The usual schedule of <paramref name="day"/>.</summary>
    public DaySchedule On(DayOfWeek day)
        => Days[(int)day];

    /// <summary>Two weekly schedules are equal when every day has the same schedule.</summary>
    public bool Equals(WeeklySchedule? other)
        => other is not null && Days.SequenceEqual(other.Days);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var day in Days)
        {
            hash.Add(day);
        }

        return hash.ToHashCode();
    }
}
