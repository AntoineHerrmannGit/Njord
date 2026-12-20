using Njord.Serialization;

namespace Njord.Bus.Protocol;

/// <summary>The reply of a command handler: the command is accepted, or rejected for a business reason.</summary>
/// <param name="IsAccepted">True when the handler accepted the command.</param>
/// <param name="Reason">Why it was rejected; null when accepted.</param>
[BusMessage(BusProtocolTypeIds.CommandAcknowledgement)]
public sealed partial record CommandAcknowledgement(bool IsAccepted, string? Reason)
{
    /// <summary>The command is accepted.</summary>
    public static CommandAcknowledgement Accepted { get; } = new(true, null);

    /// <summary>The command is rejected for <paramref name="reason"/>.</summary>
    public static CommandAcknowledgement Rejected(string reason)
        => new(false, reason);
}
