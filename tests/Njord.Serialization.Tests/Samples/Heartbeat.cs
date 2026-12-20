namespace Njord.Serialization.Tests.Samples;

/// <summary>A message without members.</summary>
[BusMessage(2)]
public sealed partial record Heartbeat;
