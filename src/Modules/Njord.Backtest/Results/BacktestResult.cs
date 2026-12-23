using Njord.Domain.Currencies;
using Njord.Portfolio;

namespace Njord.Backtest.Results;

/// <summary>What a backtest gave. Positions still open at the end stay so, at their last price.</summary>
/// <param name="InitialCash">The cash at the start, in the currency of the results.</param>
/// <param name="Equity">The portfolio day by day; a day without any event has no point.</param>
/// <param name="RoundTrips">The positions closed, in the order they were.</param>
/// <param name="FinalPositions">The positions still open at the end.</param>
/// <param name="Journal">Everything that happened, in order.</param>
/// <param name="Statistics">The measures of performance.</param>
public sealed record BacktestResult(
    Money InitialCash,
    IReadOnlyList<EquityPoint> Equity,
    IReadOnlyList<RoundTrip> RoundTrips,
    IReadOnlyList<Position> FinalPositions,
    IReadOnlyList<JournalEntry> Journal,
    PerformanceStatistics Statistics);
