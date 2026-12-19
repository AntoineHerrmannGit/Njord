using Njord.Domain.Numerics;

namespace Njord.Domain.Chains;

/// <summary>The closes of the two contracts of a roll on the last trading day before it.</summary>
/// <param name="Outgoing">Close of the contract left.</param>
/// <param name="Incoming">Close of the contract held from the roll date.</param>
public readonly record struct RollPrices(Price Outgoing, Price Incoming);
