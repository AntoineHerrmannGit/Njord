using System.Collections.ObjectModel;

namespace Njord.Domain.Calendars;

/// <summary>
/// The trading sessions of one trading day, in chronological order and without overlap, e.g. a morning and an afternoon
/// session around a lunch break. A day without session is closed.
/// </summary>
public sealed record DaySchedule
{
    /// <summary>Creates a schedule.</summary>
    /// <exception cref="ArgumentException">The sessions are not in chronological order or overlap.</exception>
    public DaySchedule(IReadOnlyList<TradingSession> sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        for (var index = 1; index < sessions.Count; index++)
        {
            var previous = sessions[index - 1];
            var session = sessions[index];
            if (session.OpenFromMidnight < previous.CloseFromMidnight)
            {
                throw new ArgumentException(
                    $"Sessions must be in chronological order without overlap ({previous} then {session}).", nameof(sessions));
            }
        }

        Sessions = new ReadOnlyCollection<TradingSession>([.. sessions]);
    }

    /// <summary>A closed day: no session.</summary>
    public static DaySchedule Closed { get; } = new([]);

    /// <summary>Sessions in chronological order.</summary>
    public IReadOnlyList<TradingSession> Sessions { get; }

    /// <summary>True when the day has at least one session.</summary>
    public bool IsTradingDay
        => Sessions.Count > 0;

    /// <summary>A day with a single session.</summary>
    public static DaySchedule OneSession(TimeOnly open, TimeOnly close, bool opensPreviousDay = false)
        => new([new TradingSession(open, close, opensPreviousDay)]);

    /// <summary>Two schedules are equal when they have the same sessions.</summary>
    public bool Equals(DaySchedule? other)
        => other is not null && Sessions.SequenceEqual(other.Sessions);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var session in Sessions)
        {
            hash.Add(session);
        }

        return hash.ToHashCode();
    }

    /// <summary>The sessions, e.g. <c>09:00-11:30 12:30-15:30</c>, or <c>closed</c>.</summary>
    public override string ToString()
        => IsTradingDay ? string.Join(' ', Sessions) : "closed";
}
