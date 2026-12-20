namespace Njord.Serialization;

/// <summary>A message type of the contracts, as listed by the generated catalog.</summary>
/// <param name="MessageType">Identifier of the message type on the wire.</param>
/// <param name="Name">Full name of the message type, e.g. <c>Njord.Contracts.MarketData.QuoteUpdate</c>.</param>
public sealed record BusContractDescription(MessageTypeId MessageType, string Name);
