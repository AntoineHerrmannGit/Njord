using Njord.Domain.Time;

namespace Njord.Domain.MarketData;

/// <summary>
/// A run of consecutive UTC days, both ends included: the unit in which the history is retrieved and kept. Days are
/// UTC calendar days, the same for every venue, so a day of history never depends on a trading calendar.
/// </summary>
public readonly record struct DayRange
{
    /// <summary>Creates a range.</summary>
    /// <exception cref="ArgumentException"><paramref name="last"/> is before <paramref name="first"/>.</exception>
    public DayRange(DateOnly first, DateOnly last)
    {
        if (last < first)
        {
            throw new ArgumentException($"A range of days cannot end ({last}) before it starts ({first}).", nameof(last));
        }

        First = first;
        Last = last;
    }

    /// <summary>First day, included.</summary>
    public DateOnly First { get; }

    /// <summary>Last day, included.</summary>
    public DateOnly Last { get; }

    /// <summary>Number of days.</summary>
    public int Count
        => Last.DayNumber - First.DayNumber + 1;

    /// <summary>The days, in order.</summary>
    public IEnumerable<DateOnly> Days
    {
        get
        {
            for (var day = First; day <= Last; day = day.AddDays(1))
            {
                yield return day;
            }
        }
    }

    /// <summary>The days that hold some instant of the half-open period from <paramref name="from"/> to <paramref name="until"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="until"/> is not after <paramref name="from"/>.</exception>
    public static DayRange Covering(Timestamp from, Timestamp until)
    {
        if (until <= from)
        {
            throw new ArgumentException($"A period must end after it starts ({from} to {until}).", nameof(until));
        }

        var lastInstant = new Timestamp(until.Nanoseconds - 1);
        return new(DayOf(from), DayOf(lastInstant));
    }

    /// <summary>
    /// Groups <paramref name="days"/> into runs of consecutive days, in order: e.g. the 1st, 2nd and 5th make two
    /// runs, 1st to 2nd and 5th to 5th. Duplicates count once.
    /// </summary>
    public static IReadOnlyList<DayRange> RunsOf(IEnumerable<DateOnly> days)
    {
        var runs = new List<DayRange>();
        DateOnly? runStart = null;
        DateOnly? runEnd = null;
        foreach (var day in days.Distinct().Order())
        {
            if (runEnd is not null && day == runEnd.Value.AddDays(1))
            {
                runEnd = day;
                continue;
            }

            if (runStart is not null && runEnd is not null)
            {
                runs.Add(new DayRange(runStart.Value, runEnd.Value));
            }

            runStart = day;
            runEnd = day;
        }

        if (runStart is not null && runEnd is not null)
        {
            runs.Add(new DayRange(runStart.Value, runEnd.Value));
        }

        return runs;
    }

    /// <summary>The UTC day of <paramref name="time"/>.</summary>
    public static DateOnly DayOf(Timestamp time)
        => DateOnly.FromDateTime(time.ToDateTime());

    /// <summary>Midnight UTC at the start of <paramref name="day"/>.</summary>
    public static Timestamp StartOf(DateOnly day)
        => Timestamp.FromDateTime(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    /// <summary>True when <paramref name="day"/> is in the range.</summary>
    public bool Contains(DateOnly day)
        => day >= First && day <= Last;

    /// <summary>E.g. <c>2026-12-01..2026-12-21</c>.</summary>
    public override string ToString()
        => $"{First:yyyy-MM-dd}..{Last:yyyy-MM-dd}";
}
