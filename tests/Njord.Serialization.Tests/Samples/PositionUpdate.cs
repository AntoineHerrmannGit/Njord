namespace Njord.Serialization.Tests.Samples;

/// <summary>A fixed-size struct message, written and read without allocation.</summary>
[BusMessage(3)]
public readonly partial record struct PositionUpdate(long Sequence, Point Position, Side Side);
