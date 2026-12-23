using System.Globalization;

namespace Njord.Domain.Calendars;

/// <summary>
/// A period of continuous trading within a trading day, in the local time of the calendar, e.g. 09:30 to 16:00 in New
/// York. A session may open the evening before its trading day, e.g. a futures session from 17:00 the day before to
/// 16:00; it lasts at most 24 hours.
/// </summary>
public readonly record struct TradingSession
{
    private const string PreviousDayMark = "(-1)";

    /// <summary>Creates a session.</summary>
    /// <param name="open">Local opening time, included.</param>
    /// <param name="close">Local closing time, excluded.</param>
    /// <param name="opensPreviousDay">True when the session opens on the calendar day before its trading day.</param>
    /// <exception cref="ArgumentException">
    /// A same-day session does not close after it opens, or an overnight session lasts more than 24 hours.
    /// </exception>
    public TradingSession(TimeOnly open, TimeOnly close, bool opensPreviousDay = false)
    {
        if (!opensPreviousDay && close <= open)
        {
            throw new ArgumentException($"A session must close after it opens ({open} to {close}).", nameof(close));
        }

        if (opensPreviousDay && close > open)
        {
            throw new ArgumentException(
                $"A session opening the day before lasts at most 24 hours ({open} to {close}).", nameof(close));
        }

        Open = open;
        Close = close;
        OpensPreviousDay = opensPreviousDay;
    }

    /// <summary>Local opening time, included.</summary>
    public TimeOnly Open { get; }

    /// <summary>Local closing time, excluded.</summary>
    public TimeOnly Close { get; }

    /// <summary>True when the session opens on the calendar day before its trading day.</summary>
    public bool OpensPreviousDay { get; }

    /// <summary>Opening time as a duration from midnight of the trading day; negative when it opens the day before.</summary>
    public TimeSpan OpenFromMidnight
        => OpensPreviousDay ? Open.ToTimeSpan() - TimeSpan.FromDays(1) : Open.ToTimeSpan();

    /// <summary>Closing time as a duration from midnight of the trading day.</summary>
    public TimeSpan CloseFromMidnight
        => Close.ToTimeSpan();

    /// <summary>
    /// Reads a session as <see cref="ToString"/> writes it: <c>09:30-16:00</c>, or <c>17:00(-1)-16:00</c> when it opens
    /// the day before.
    /// </summary>
    public static bool TryParse(string? text, out TradingSession session)
    {
        session = default;
        if (text is null)
        {
            return false;
        }

        var opensPreviousDay = text.Contains(PreviousDayMark, StringComparison.Ordinal);
        var times = text.Replace(PreviousDayMark, string.Empty, StringComparison.Ordinal).Split('-');
        if (times.Length != 2 || !TryParseTime(times[0], out var open) || !TryParseTime(times[1], out var close))
        {
            return false;
        }

        if (opensPreviousDay ? close > open : close <= open)
        {
            return false;
        }

        session = new TradingSession(open, close, opensPreviousDay);
        return session.ToString() == text;
    }

    /// <summary>The session, e.g. <c>09:30-16:00</c> or <c>17:00(-1)-16:00</c>.</summary>
    public override string ToString()
        => OpensPreviousDay ? $"{Open:HH\\:mm}(-1)-{Close:HH\\:mm}" : $"{Open:HH\\:mm}-{Close:HH\\:mm}";

    private static bool TryParseTime(string text, out TimeOnly time)
        => TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
}
