using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Strategies;

/// <summary>What is held of an instrument at one instant, and what it earns.</summary>
/// <param name="Instrument">The instrument.</param>
/// <param name="Quantity">The quantity held; negative when short.</param>
/// <param name="AverageCost">The average price paid, or received when short; zero when flat.</param>
/// <param name="MarketValue">What the quantity is worth on the market, negative when short.</param>
/// <param name="UnrealizedPnl">The profit of the quantity held at the last price.</param>
/// <param name="TotalPnl">Everything the instrument brought since the start, fees deducted.</param>
public readonly record struct StrategyPosition(
    InstrumentId Instrument,
    Quantity Quantity,
    decimal AverageCost,
    Money MarketValue,
    Money UnrealizedPnl,
    Money TotalPnl)
{
    /// <summary>True when something was bought and is still held.</summary>
    public bool IsLong
        => Quantity > Quantity.Zero;

    /// <summary>True when something was sold and is still owed.</summary>
    public bool IsShort
        => Quantity < Quantity.Zero;

    /// <summary>True when nothing is held.</summary>
    public bool IsFlat
        => Quantity == Quantity.Zero;
}
