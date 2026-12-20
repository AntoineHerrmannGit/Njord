using Njord.Bus.Frames;
using Njord.Serialization;

namespace Njord.Bus.Routing;

/// <summary>Selects the routing tree of a kind and a type of message.</summary>
/// <param name="Kind">Kind of message.</param>
/// <param name="MessageType">Type of message; <see cref="MessageTypeId.None"/> for the subscriptions to any type.</param>
internal readonly record struct RouteKey(MessageKind Kind, MessageTypeId MessageType);
