using Njord.Domain.Numerics;

namespace Njord.Contracts.MarketData;

/// <summary>One price level of an order book.</summary>
/// <param name="Price">Price of the level.</param>
/// <param name="Quantity">Total quantity at that price.</param>
/// <param name="Orders">Number of orders at that price; zero when the venue does not publish it.</param>
public readonly record struct BookLevel(Price Price, Quantity Quantity, int Orders);
