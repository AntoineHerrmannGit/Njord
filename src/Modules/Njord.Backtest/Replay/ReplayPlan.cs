using Njord.Domain.Calendars;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>
/// What to replay: series over a period, as they were known at a date, with the sessions of the markets. The same plan
/// always gives the same replay.
/// </summary>
public sealed record ReplayPlan
{
    /// <summary>Creates a plan.</summary>
    /// <param name="series">
    /// The series, without duplicate. Their order decides between two bars, two quotes or two trades known at the same
    /// instant.
    /// </param>
    /// <param name="sessions">The sessions of the markets, over the period.</param>
    /// <param name="from">Start of the period, included.</param>
    /// <param name="until">End of the period, excluded.</param>
    /// <param name="asOf">Date of knowledge: later corrections of the history are ignored.</param>
    /// <exception cref="ArgumentException">
    /// There is no series, a series is there twice, the period is empty, or it ends after <paramref name="asOf"/>.
    /// </exception>
    public ReplayPlan(IReadOnlyList<SeriesKey> series, TradingSessionSet sessions, Timestamp from, Timestamp until, Timestamp asOf)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(sessions);
        if (series.Count == 0)
        {
            throw new ArgumentException("A replay needs at least one series.", nameof(series));
        }

        if (series.Distinct().Count() != series.Count)
        {
            throw new ArgumentException("A series is replayed only once.", nameof(series));
        }

        if (until <= from)
        {
            throw new ArgumentException($"A replay must end after it starts ({from} to {until}).", nameof(until));
        }

        if (asOf < until)
        {
            throw new ArgumentException($"A replay until {until} cannot be known at {asOf}.", nameof(asOf));
        }

        Series = series.ToArray();
        Sessions = sessions;
        From = from;
        Until = until;
        AsOf = asOf;
    }

    /// <summary>The series, in the order that decides between events of the same kind and instant.</summary>
    public IReadOnlyList<SeriesKey> Series { get; }

    /// <summary>The sessions of the markets.</summary>
    public TradingSessionSet Sessions { get; }

    /// <summary>The corporate actions of the instruments, in any order; those outside the period are left out.</summary>
    public IReadOnlyList<ScheduledCorporateAction> CorporateActions { get; init; } = [];

    /// <summary>The expiries of the futures and options, in any order; those outside the period are left out.</summary>
    public IReadOnlyList<ScheduledExpiry> Expiries { get; init; } = [];

    /// <summary>Start of the period, included.</summary>
    public Timestamp From { get; }

    /// <summary>End of the period, excluded.</summary>
    public Timestamp Until { get; }

    /// <summary>Date of knowledge of the history.</summary>
    public Timestamp AsOf { get; }
}
