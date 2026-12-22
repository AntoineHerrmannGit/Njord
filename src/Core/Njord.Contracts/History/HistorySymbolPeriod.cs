namespace Njord.Contracts.History;

/// <summary>The days of a load on which its instrument had a symbol.</summary>
/// <param name="Symbol">The Njord symbol, e.g. <c>EQ:FB.US</c>.</param>
/// <param name="FirstDay">The first UTC day, included.</param>
/// <param name="LastDay">The last UTC day, included.</param>
public sealed record HistorySymbolPeriod(string Symbol, DateOnly FirstDay, DateOnly LastDay);
