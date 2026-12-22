using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Reference;

/// <summary>The days an instrument had a Njord symbol, such as <c>EQ:FB.US</c> until June 8th, 2022.</summary>
/// <param name="Symbol">The symbol.</param>
/// <param name="Days">The days, first and last included.</param>
public sealed record SymbolPeriod(NjordSymbol Symbol, DayRange Days);
