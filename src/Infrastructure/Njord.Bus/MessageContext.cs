using Njord.Bus.Topics;
using Njord.Domain.Time;

namespace Njord.Bus;

/// <summary>What a handler knows about the message it receives, besides the message itself.</summary>
/// <param name="Topic">Topic the message was sent on.</param>
/// <param name="SentAt">When its sender sent it.</param>
/// <param name="Sequence">For an event, its number among the events of its producer on its topic; otherwise 0.</param>
/// <param name="Producer">For an event, the client that published it; otherwise empty.</param>
public readonly record struct MessageContext(BusTopic Topic, Timestamp SentAt, long Sequence, Guid Producer);
