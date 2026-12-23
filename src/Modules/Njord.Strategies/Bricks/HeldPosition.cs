using Njord.Domain.MarketData;
using Njord.Domain.Numerics;

namespace Njord.Strategies.Bricks;

/// <summary>What is held of an instrument, and what happened since it was entered.</summary>
public sealed class HeldPosition
{
    internal HeldPosition()
    {
    }

    /// <summary>The quantity; negative when short, zero when nothing is held.</summary>
    public Quantity Quantity { get; private set; }

    /// <summary>The average price it was entered at, restated by splits; undefined when nothing is held.</summary>
    public Price EntryPrice { get; private set; } = Price.Undefined;

    /// <summary>The highest price since the entry when long, the lowest when short; undefined when nothing is held.</summary>
    public Price BestPrice { get; private set; } = Price.Undefined;

    /// <summary>
    /// The distance of the stop when the position was entered: what each unit risked. <see cref="double.NaN"/> without
    /// stop.
    /// </summary>
    public double InitialRisk { get; internal set; } = double.NaN;

    /// <summary>Number of bars that ended since the entry.</summary>
    public int BarsHeld { get; private set; }

    /// <summary>Number of bars that ended since the last exit; null before the first one.</summary>
    public int? BarsSinceExit { get; private set; }

    /// <summary>True when something was bought and is still held.</summary>
    public bool IsLong
        => Quantity > Quantity.Zero;

    /// <summary>True when something was sold and is still owed.</summary>
    public bool IsShort
        => Quantity < Quantity.Zero;

    /// <summary>True when nothing is held.</summary>
    public bool IsFlat
        => Quantity == Quantity.Zero;

    /// <summary>Counts a bar.</summary>
    internal void Count(in Bar bar)
    {
        if (IsFlat)
        {
            BarsSinceExit++;
            return;
        }

        BarsHeld++;
        if (BestPrice.IsDefined)
        {
            BestPrice = IsLong ? Price.Max(BestPrice, bar.High) : Price.Min(BestPrice, bar.Low);
        }
    }

    /// <summary>The quantity is now <paramref name="quantity"/>, after a trade at <paramref name="price"/>.</summary>
    /// <returns>True when the position was entered or increased.</returns>
    internal bool ChangeTo(Quantity quantity, Price price)
    {
        var previous = Quantity;
        Quantity = quantity;
        if (IsFlat)
        {
            Close(previous);
            return false;
        }

        var isSameSide = previous.IsPositive == quantity.IsPositive;
        if (previous == Quantity.Zero || !isSameSide)
        {
            Enter(price);
            return true;
        }

        var added = Quantity.Abs(quantity) - Quantity.Abs(previous);
        if (!added.IsPositive)
        {
            return false;
        }

        if (EntryPrice.IsDefined && price.IsDefined)
        {
            var part = added.ToDouble() / Quantity.Abs(quantity).ToDouble();
            EntryPrice = Price.FromDouble(EntryPrice.ToDouble() + (part * (price.ToDouble() - EntryPrice.ToDouble())));
        }

        return true;
    }

    /// <summary>Restates the position after a change of capital, which left <paramref name="quantity"/>.</summary>
    internal void Rescale(double priceFactor, Quantity quantity)
    {
        Quantity = quantity;
        InitialRisk *= priceFactor;
        if (EntryPrice.IsDefined)
        {
            EntryPrice = Price.FromDouble(EntryPrice.ToDouble() * priceFactor);
            BestPrice = Price.FromDouble(BestPrice.ToDouble() * priceFactor);
        }
    }

    private void Enter(Price price)
    {
        EntryPrice = price;
        BestPrice = price;
        BarsHeld = 0;
        InitialRisk = double.NaN;
    }

    private void Close(Quantity previous)
    {
        Enter(Price.Undefined);
        if (previous != Quantity.Zero)
        {
            BarsSinceExit = 0;
        }
    }
}
