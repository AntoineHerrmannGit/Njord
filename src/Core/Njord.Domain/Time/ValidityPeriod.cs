namespace Njord.Domain.Time;

/// <summary>
/// A half-open period of time, from an instant included to an optional instant excluded: the listing of an instrument,
/// or the period an identifier designates it. Open-ended while <see cref="Until"/> is null.
/// </summary>
public readonly record struct ValidityPeriod
{
    /// <summary>Creates a period.</summary>
    /// <exception cref="ArgumentException"><paramref name="until"/> is not after <paramref name="from"/>.</exception>
    public ValidityPeriod(Timestamp from, Timestamp? until = null)
    {
        if (until is not null && until <= from)
        {
            throw new ArgumentException($"A period must end after it starts ({from} to {until}).", nameof(until));
        }

        From = from;
        Until = until;
    }

    /// <summary>First instant of the period, included.</summary>
    public Timestamp From { get; }

    /// <summary>End of the period, excluded; null while the period is open.</summary>
    public Timestamp? Until { get; }

    /// <summary>True while the period has no end.</summary>
    public bool IsOpen
        => Until is null;

    /// <summary>An open period starting at <paramref name="from"/>.</summary>
    public static ValidityPeriod Since(Timestamp from)
        => new(from);

    /// <summary>True when <paramref name="time"/> falls within the period.</summary>
    public bool Contains(Timestamp time)
        => time >= From && (Until is null || time < Until);

    /// <summary>True when the two periods share at least one instant.</summary>
    public bool Overlaps(ValidityPeriod other)
    {
        var startsBeforeOtherEnds = other.Until is null || From < other.Until;
        var otherStartsBeforeThisEnds = Until is null || other.From < Until;
        return startsBeforeOtherEnds && otherStartsBeforeThisEnds;
    }

    /// <summary>The same period, ended at <paramref name="until"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="until"/> is not after the start of the period.</exception>
    public ValidityPeriod EndAt(Timestamp until)
        => new(From, until);

    /// <summary>The period, e.g. <c>[2026-01-01T00:00:00.000000000Z, open)</c>.</summary>
    public override string ToString()
        => $"[{From}, {Until?.ToString() ?? "open"})";
}
