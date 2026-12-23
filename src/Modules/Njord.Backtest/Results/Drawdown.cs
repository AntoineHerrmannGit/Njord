namespace Njord.Backtest.Results;

/// <summary>The deepest fall of the value from a high, on daily values.</summary>
/// <param name="Depth">Share of the high that was lost, e.g. 0.2.</param>
/// <param name="PeakDay">Day of the high; null when it is the start.</param>
/// <param name="TroughDay">Day of the low.</param>
/// <param name="RecoveryDay">First day the high was reached again; null when it never was.</param>
public sealed record Drawdown(double Depth, DateOnly? PeakDay, DateOnly TroughDay, DateOnly? RecoveryDay);
