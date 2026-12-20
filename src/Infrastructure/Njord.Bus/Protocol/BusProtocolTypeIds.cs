namespace Njord.Bus.Protocol;

/// <summary>Type identifiers of the messages of the bus protocol itself, in the range 1–99 (docs/04-protocole-bus.md §8.1).</summary>
public static class BusProtocolTypeIds
{
    /// <summary><see cref="ReplyFailure"/>.</summary>
    public const ushort ReplyFailure = 1;

    /// <summary><see cref="CommandAcknowledgement"/>.</summary>
    public const ushort CommandAcknowledgement = 2;
}
