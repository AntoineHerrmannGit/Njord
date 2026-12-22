namespace Njord.Connector.Massive.Reference;

/// <summary>A ticker a company had from one day, until the day it took another one.</summary>
internal sealed record TickerRun(string Ticker, DateOnly From, DateOnly? Until);
