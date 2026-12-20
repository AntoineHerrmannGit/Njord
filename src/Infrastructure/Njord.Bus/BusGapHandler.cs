namespace Njord.Bus;

/// <summary>Handles events a subscription missed for good: typically by asking the owning service for a snapshot.</summary>
public delegate ValueTask BusGapHandler(BusGap gap, CancellationToken cancellationToken);
