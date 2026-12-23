using Njord.Domain.Calendars;

namespace Njord.Strategies;

/// <summary>A session of a market that opens or closes.</summary>
/// <param name="Instruments">The instruments of the strategy that trade on these hours.</param>
/// <param name="Window">Its opening and its closing.</param>
public sealed record MarketSession(IReadOnlyList<StrategyInstrument> Instruments, SessionWindow Window);
