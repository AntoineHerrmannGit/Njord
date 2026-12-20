using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Frames;

/// <summary>
/// Routing information of a message, read by the bus without ever reading the payload. Built by the factory of its
/// kind, which checks the fields that kind needs.
/// </summary>
public readonly record struct BusEnvelope
{
    private BusEnvelope(
        MessageTypeId messageType,
        MessageKind kind,
        BusTopic topic,
        Timestamp sentAt,
        long sequence,
        Guid producer,
        Guid messageId,
        Guid correlationId,
        BusTopic replyTo)
    {
        if (messageType == MessageTypeId.None)
        {
            throw new ArgumentException("A message needs a message type.", nameof(messageType));
        }

        if (!topic.IsDefined)
        {
            throw new ArgumentException("A message needs a topic.", nameof(topic));
        }

        MessageType = messageType;
        Kind = kind;
        Topic = topic;
        SentAt = sentAt;
        Sequence = sequence;
        Producer = producer;
        MessageId = messageId;
        CorrelationId = correlationId;
        ReplyTo = replyTo;
    }

    /// <summary>Type of the payload.</summary>
    public MessageTypeId MessageType { get; }

    /// <summary>What the message is for, which decides how it is routed.</summary>
    public MessageKind Kind { get; }

    /// <summary>What the message is about; for a reply, the inbox of the sender of the command or request.</summary>
    public BusTopic Topic { get; }

    /// <summary>When the sender sent it.</summary>
    public Timestamp SentAt { get; }

    /// <summary>For an event, its number among the events of its producer on its topic, from 1; otherwise 0.</summary>
    public long Sequence { get; }

    /// <summary>
    /// For an event, the client that published it, stable across its reconnections: its sequence numbers count per
    /// producer and per topic. Empty otherwise.
    /// </summary>
    public Guid Producer { get; }

    /// <summary>For a command or a request, its unique identifier; otherwise empty.</summary>
    public Guid MessageId { get; }

    /// <summary>For a reply, the identifier of the command or request it answers; otherwise empty.</summary>
    public Guid CorrelationId { get; }

    /// <summary>For a command or a request, the inbox the reply is sent to; otherwise <see cref="BusTopic.None"/>.</summary>
    public BusTopic ReplyTo { get; }

    #region Factories by kind

    /// <summary>An event of <paramref name="producer"/>, numbered by it on its topic.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="sequence"/> is not positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="producer"/> is empty.</exception>
    public static BusEnvelope Event(MessageTypeId messageType, BusTopic topic, Guid producer, long sequence, Timestamp sentAt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        if (producer == Guid.Empty)
        {
            throw new ArgumentException("An event needs the identity of its producer.", nameof(producer));
        }

        return new BusEnvelope(messageType, MessageKind.Event, topic, sentAt, sequence, producer, Guid.Empty, Guid.Empty, BusTopic.None);
    }

    /// <summary>A command, acknowledged by a reply to <paramref name="replyTo"/>.</summary>
    public static BusEnvelope Command(MessageTypeId messageType, BusTopic topic, Guid messageId, BusTopic replyTo, Timestamp sentAt)
        => Asking(messageType, MessageKind.Command, topic, messageId, replyTo, sentAt);

    /// <summary>A request, answered by a reply to <paramref name="replyTo"/>.</summary>
    public static BusEnvelope Request(MessageTypeId messageType, BusTopic topic, Guid messageId, BusTopic replyTo, Timestamp sentAt)
        => Asking(messageType, MessageKind.Request, topic, messageId, replyTo, sentAt);

    /// <summary>The reply to the command or request <paramref name="correlationId"/>, sent to its inbox.</summary>
    /// <exception cref="ArgumentException"><paramref name="correlationId"/> is empty.</exception>
    public static BusEnvelope Reply(MessageTypeId messageType, BusTopic inbox, Guid correlationId, Timestamp sentAt)
    {
        if (correlationId == Guid.Empty)
        {
            throw new ArgumentException("A reply needs the identifier of the message it answers.", nameof(correlationId));
        }

        return new BusEnvelope(messageType, MessageKind.Reply, inbox, sentAt, 0, Guid.Empty, Guid.Empty, correlationId, BusTopic.None);
    }

    private static BusEnvelope Asking(MessageTypeId messageType, MessageKind kind, BusTopic topic, Guid messageId, BusTopic replyTo, Timestamp sentAt)
    {
        if (messageId == Guid.Empty)
        {
            throw new ArgumentException("A command or a request needs a message identifier.", nameof(messageId));
        }

        if (!replyTo.IsDefined)
        {
            throw new ArgumentException("A command or a request needs an inbox for its reply.", nameof(replyTo));
        }

        return new BusEnvelope(messageType, kind, topic, sentAt, 0, Guid.Empty, messageId, Guid.Empty, replyTo);
    }

    #endregion
}
