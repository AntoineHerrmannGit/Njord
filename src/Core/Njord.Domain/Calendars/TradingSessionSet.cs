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

    /// <summary>Builds the set; the calendar at index i gets <see cref="TradingCalendarId"/> i.</summary>
    /// <param name="calendars">The windows of each calendar, in chronological order and without overlap.</param>
    /// <exception cref="ArgumentException">The windows of a calendar are not in chronological order or overlap.</exception>
    public TradingSessionSet(IReadOnlyList<IReadOnlyList<SessionWindow>> calendars)
    {
        ArgumentNullException.ThrowIfNull(calendars);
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
    /// True when the market of <paramref name="calendar"/> is in session at <paramref name="time"/>; always for a
    /// continuous one.
    /// </summary>
    public bool IsOpen(TradingCalendarId calendar, Timestamp time)
    {
        if (calendar.IsContinuous)
        {
            return true;
        }

        // Finds the last window opening at or before the time, then checks it has not closed yet.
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

        return candidate >= 0 && time < _closes[candidate];
    }
}
