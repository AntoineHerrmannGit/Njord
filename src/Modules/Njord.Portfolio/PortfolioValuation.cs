using Njord.Domain.Currencies;
using Njord.Domain.Instruments;

namespace Njord.Portfolio;

/// <summary>What a portfolio is worth at one instant, in its base currency.</summary>
/// <param name="Cash">Cash of every currency.</param>
/// <param name="PendingPayments">Dividends earned and owed, not paid yet.</param>
/// <param name="Positions">What the positions add to the cash.</param>
/// <param name="MissingRates">
/// Currencies held that cannot be converted: their amounts are left out, so the total is not reliable.
/// </param>
/// <param name="UnpricedInstruments">Instruments held that never had a price, counted for zero.</param>
public sealed record PortfolioValuation(
    Money Cash,
    Money PendingPayments,
    Money Positions,
    IReadOnlyList<Currency> MissingRates,
    IReadOnlyList<InstrumentId> UnpricedInstruments)
{
    /// <summary>Total value.</summary>
    public Money Total
        => Cash + PendingPayments + Positions;

    /// <summary>True when every amount was converted and every instrument priced.</summary>
    public bool IsComplete
        => MissingRates.Count == 0 && UnpricedInstruments.Count == 0;
}
