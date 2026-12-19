namespace Njord.Domain.Calendars;

/// <summary>
/// Position of a calendar in the <see cref="TradingSessionSet"/> of a session, or <see cref="Continuous"/> for an
/// instrument without calendar, which trades at any time.
/// </summary>
/// <param name="Value">Index of the calendar, from 0; -1 for <see cref="Continuous"/>.</param>
public readonly record struct TradingCalendarId(int Value)
{
    /// <summary>No calendar: the instrument trades at any time.</summary>
    public static TradingCalendarId Continuous
        => new(-1);

    /// <summary>True for an instrument without calendar.</summary>
    public bool IsContinuous
        => Value < 0;

    /// <summary>Text such as <c>calendar #3</c> or <c>continuous</c>.</summary>
    public override string ToString()
        => IsContinuous ? "continuous" : $"calendar #{Value}";
}
