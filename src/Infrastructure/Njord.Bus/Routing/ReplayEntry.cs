using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Routing;

/// <summary>
/// An event kept for replay: where its bytes lie in the storage of its topic, and what replaying it needs to know
/// without reading them. Holds no reference, so that the garbage collector never walks the events kept.
/// </summary>
/// <param name="Position">Order of arrival in the whole buffer.</param>
/// <param name="Sequence">Sequence number of the event, for its producer on its topic.</param>
/// <param name="Producer">The client that published it.</param>
/// <param name="MessageType">Type of the message.</param>
/// <param name="RecordedAt">When the router recorded it.</param>
/// <param name="Offset">Start of its frame in the storage of its topic.</param>
/// <param name="Size">Length of its frame, in bytes.</param>
internal readonly record struct ReplayEntry(
    long Position, long Sequence, Guid Producer, MessageTypeId MessageType, Timestamp RecordedAt, int Offset, int Size);
