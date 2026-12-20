namespace Njord.Bus.Frames;

/// <summary>
/// What the bus carries: an envelope and an opaque payload. The payload is never modified once the frame is built, so
/// one frame is shared by every subscriber it is delivered to.
/// </summary>
/// <param name="Envelope">Routing information.</param>
/// <param name="Payload">The serialized message.</param>
public sealed record BusFrame(BusEnvelope Envelope, ReadOnlyMemory<byte> Payload);
