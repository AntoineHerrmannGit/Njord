namespace Njord.Backtest.Results;

/// <summary>
/// The portfolio at the end of a weekday, in its base currency. The days are those of the UTC calendar, and what
/// happens on a week-end belongs to the nearest weekday.
/// </summary>
/// <param name="Day">The day.</param>
/// <param name="Equity">Total value: cash, dividends to be paid and positions.</param>
/// <param name="Cash">Cash of every currency.</param>
/// <param name="GrossExposure">Market value of the positions, long and short added.</param>
/// <param name="NetExposure">Market value of the long positions less that of the short ones.</param>
/// <param name="TradedValue">Value bought and sold during the day by orders.</param>
/// <param name="Fees">Commissions and taxes of the day.</param>
/// <param name="IsComplete">False when an instrument held had no price, or a currency no rate: the value is then wrong.</param>
public sealed record EquityPoint(
    DateOnly Day,
    decimal Equity,
    decimal Cash,
    decimal GrossExposure,
    decimal NetExposure,
    decimal TradedValue,
    decimal Fees,
    bool IsComplete);
