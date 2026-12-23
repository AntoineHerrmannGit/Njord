using Njord.Domain.Calendars;
using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>The openings and closings of the sessions of a calendar that happen during a replay.</summary>
internal sealed class SessionReplaySource : ReplaySource
{
    private readonly TradingCalendarId _calendar;
    private readonly List<SessionWindow> _sessions;
    private readonly Timestamp _from;
    private readonly Timestamp _until;
    private int _index = -1;
    private bool _isClosing = true;

    /// <summary>Creates the source of <paramref name="calendar"/>.</summary>
    public SessionReplaySource(TradingCalendarId calendar, IReadOnlyList<SessionWindow> sessions, Timestamp from, Timestamp until)
    {
        _calendar = calendar;
        _sessions = sessions.Where(session => session.Close > from && session.Open < until).ToList();
        _from = from;
        _until = until;
    }

    /// <inheritdoc />
    public override ReplayOrder Order
    {
        get
        {
            var session = _sessions[_index];
            if (_isClosing)
            {
                return new ReplayOrder(session.Close, ReplayRank.SessionClose, _calendar.Value);
            }

            var openingOrStart = session.Open > _from ? session.Open : _from;
            return new ReplayOrder(openingOrStart, ReplayRank.SessionOpen, _calendar.Value);
        }
    }

    /// <inheritdoc />
    public override void Start(CancellationToken cancellationToken)
    {
        // The sessions are already in memory.
    }

    /// <inheritdoc />
    public override bool TryMoveNext()
    {
        if (!_isClosing)
        {
            _isClosing = true;
            return _sessions[_index].Close <= _until;
        }

        if (_index + 1 >= _sessions.Count)
        {
            return false;
        }

        _index++;
        _isClosing = false;
        return true;
    }

    /// <inheritdoc />
    public override ValueTask<bool> LoadNextAsync()
    {
        var isFirstCall = _index < 0;
        return ValueTask.FromResult(isFirstCall && TryMoveNext());
    }

    /// <inheritdoc />
    public override void Deliver(IReplayHandler handler)
    {
        if (_isClosing)
        {
            handler.OnSessionClosed(_calendar, _sessions[_index]);
        }
        else
        {
            handler.OnSessionOpened(_calendar, _sessions[_index]);
        }
    }

    /// <inheritdoc />
    public override ValueTask DisposeAsync()
        => ValueTask.CompletedTask;
}
