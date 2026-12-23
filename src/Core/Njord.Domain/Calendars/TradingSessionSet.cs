using Njord.Domain.Time;

namespace Njord.Domain.Calendars;

/// <summary>
/// The sessions of the calendars of a trading session, in UTC, for the hot path. The windows of every calendar are
/// stored end to end in two arrays (opening and closing instants), and a calendar is a range of them. The set covers the
/// trading days it was built for: outside them, the market is closed. <see cref="IsOpen"/> is a binary search, with no
/// allocation, no lock and no exception; an unknown <see cref="TradingCalendarId"/> is a bug.
/// </summary>
public sealed class TradingSessionSet
{
    private readonly Timestamp[] _opens;
    private readonly Timestamp[] _closes;
    private readonly int[] _firstWindow;
    private readonly int[] _windowCount;
    private readonly Timestamp[][] _dayCloses;

    /// <summary>Builds the set; the calendar at index i gets <see cref="TradingCalendarId"/> i.</summary>
    /// <param name="calendars">The windows of each calendar, in chronological order and without overlap.</param>
    /// <param name="dayCloses">The closing instants of the trading days of each calendar, in chronological order.</param>
    /// <exception cref="ArgumentException">
    /// The windows or the closes of a calendar are not in chronological order, windows overlap, or a calendar has no
    /// list of closes.
    /// </exception>
    public TradingSessionSet(IReadOnlyList<IReadOnlyList<SessionWindow>> calendars, IReadOnlyList<IReadOnlyList<Timestamp>> dayCloses)
    {
        ArgumentNullException.ThrowIfNull(calendars);
        ArgumentNullException.ThrowIfNull(dayCloses);
        if (dayCloses.Count != calendars.Count)
        {
            throw new ArgumentException("Every calendar needs its closes.", nameof(dayCloses));
        }

        _dayCloses = dayCloses.Select(closes => closes.ToArray()).ToArray();
        if (_dayCloses.Any(closes => !closes.SequenceEqual(closes.Order())))
        {
            throw new ArgumentException("The closes of a calendar must be in chronological order.", nameof(dayCloses));
        }

        var windows = new List<SessionWindow>();
        _firstWindow = new int[calendars.Count];
        _windowCount = new int[calendars.Count];

        for (var index = 0; index < calendars.Count; index++)
        {
            var calendar = calendars[index];
            for (var window = 1; window < calendar.Count; window++)
            {
                if (calendar[window].Open < calendar[window - 1].Close)
                {
                    throw new ArgumentException(
                        $"The windows of calendar #{index} must be in chronological order without overlap.", nameof(calendars));
                }
            }

            _firstWindow[index] = windows.Count;
            _windowCount[index] = calendar.Count;
            windows.AddRange(calendar);
        }

        _opens = [.. windows.Select(window => window.Open)];
        _closes = [.. windows.Select(window => window.Close)];
    }

    /// <summary>Builds the set of calendars that have one session a day: each window ends its trading day.</summary>
    /// <param name="calendars">The windows of each calendar, in chronological order and without overlap.</param>
    /// <exception cref="ArgumentException">The windows of a calendar are not in chronological order or overlap.</exception>
    public TradingSessionSet(IReadOnlyList<IReadOnlyList<SessionWindow>> calendars)
        : this(calendars, [.. calendars.Select(calendar => calendar.Select(window => window.Close).ToArray())])
    {
    }

    /// <summary>A set without calendars.</summary>
    public static TradingSessionSet Empty { get; } = new([]);

    /// <summary>Number of calendars.</summary>
    public int Count
        => _firstWindow.Length;

    /// <summary>The windows of <paramref name="calendar"/>, in chronological order. Allocates: not for the hot path.</summary>
    /// <exception cref="ArgumentException"><paramref name="calendar"/> is continuous: it has no session.</exception>
    public IReadOnlyList<SessionWindow> WindowsOf(TradingCalendarId calendar)
    {
        if (calendar.IsContinuous)
        {
            throw new ArgumentException("An instrument without calendar has no session.", nameof(calendar));
        }

        var first = _firstWindow[calendar.Value];
        var windows = new SessionWindow[_windowCount[calendar.Value]];
        for (var index = 0; index < windows.Length; index++)
        {
            windows[index] = new SessionWindow(_opens[first + index], _closes[first + index]);
        }

        return windows;
    }

    /// <summary>
    /// The first close of a trading day of <paramref name="calendar"/> after <paramref name="time"/>: that of the day
    /// under way, or of the next one when the market is closed. A pause between two sessions of a day is no close. The
    /// trading day of a continuous calendar ends at midnight UTC.
    /// </summary>
    /// <returns>False when the set holds no later trading day.</returns>
    public bool TryGetDayClose(TradingCalendarId calendar, Timestamp time, out Timestamp close)
    {
        if (calendar.IsContinuous)
        {
            var today = DateOnly.FromDateTime(time.ToDateTime());
            close = Timestamp.FromDateTime(today.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
            return true;
        }

        var closes = _dayCloses[calendar.Value];
        var low = 0;
        var high = closes.Length;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (closes[middle] <= time)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        close = low < closes.Length ? closes[low] : Timestamp.MaxValue;
        return low < closes.Length;
    }

    /// <summary>
    /// True when the market of <paramref name="calendar"/> is in session at <paramref name="time"/>; always for a
    /// continuous one.
    /// </summary>
    public bool IsOpen(TradingCalendarId calendar, Timestamp time)
    {
        if (calendar.IsContinuous)
        {
            return true;
        }

        var candidate = LastWindowOpenedBy(calendar, time);
        return candidate >= 0 && time < _closes[candidate];
    }

    /// <summary>
    /// True when the market of <paramref name="calendar"/> is in session at some instant from <paramref name="from"/>
    /// included to <paramref name="until"/> excluded, e.g. during a bar; always for a continuous one.
    /// </summary>
    public bool IsOpenDuring(TradingCalendarId calendar, Timestamp from, Timestamp until)
    {
        if (calendar.IsContinuous)
        {
            return true;
        }

        // Among the windows that open before the end, the last one is the last to close.
        var candidate = LastWindowOpenedBy(calendar, new Timestamp(until.Nanoseconds - 1));
        return candidate >= 0 && from < _closes[candidate];
    }

    /// <summary>Position of the last window that opens at or before <paramref name="time"/>; -1 when there is none.</summary>
    private int LastWindowOpenedBy(TradingCalendarId calendar, Timestamp time)
    {
        var low = _firstWindow[calendar.Value];
        var high = low + _windowCount[calendar.Value] - 1;
        var candidate = -1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            if (_opens[middle] <= time)
            {
                candidate = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return candidate;
    }
}
