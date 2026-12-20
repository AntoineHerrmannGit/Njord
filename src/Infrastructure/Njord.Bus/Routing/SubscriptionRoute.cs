using Njord.Bus.Frames;
using Njord.Bus.Topics;
using Njord.Serialization;

namespace Njord.Bus.Routing;

/// <summary>What a subscription of a client receives, as declared to the router.</summary>
/// <param name="Id">Identifier of the subscription, unique within its client.</param>
/// <param name="Pattern">Topics it listens to.</param>
/// <param name="Kind">Kind of message it receives.</param>
/// <param name="MessageType">Type of message it receives; <see cref="MessageTypeId.None"/> for any type (replies).</param>
public sealed record SubscriptionRoute(long Id, TopicPattern Pattern, MessageKind Kind, MessageTypeId MessageType)
{
    /// <summary>True when <paramref name="envelope"/> is for this subscription.</summary>
    public bool Accepts(in BusEnvelope envelope)
        => Accepts(envelope.Kind, envelope.MessageType, envelope.Topic);

    /// <summary>True when a message of <paramref name="kind"/> and <paramref name="messageType"/> on <paramref name="topic"/> is for this subscription.</summary>
    public bool Accepts(MessageKind kind, MessageTypeId messageType, BusTopic topic)
        => kind == Kind
            && (MessageType == MessageTypeId.None || MessageType == messageType)
            && Pattern.Matches(topic);
}
