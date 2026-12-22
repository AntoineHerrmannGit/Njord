namespace Njord.Domain.Rates;

/// <summary>
/// The yield of a bond worth exactly its face value: its coupon rate, paid twice a year (bond-equivalent yield).
/// </summary>
/// <param name="Years">The maturity, in years: 0.25 for three months.</param>
/// <param name="Percent">The yield in percent, as published: 5.02 for 5.02 %.</param>
public readonly record struct ParYield(double Years, double Percent);
