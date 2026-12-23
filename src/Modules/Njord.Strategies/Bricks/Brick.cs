using Njord.Domain.MarketData;

namespace Njord.Strategies.Bricks;

/// <summary>
/// A piece of a <see cref="ComposedStrategy"/>: a condition, a size, a distance, a measure. It serves one instrument.
/// </summary>
public abstract class Brick
{
    private BrickSite? _site;

    /// <summary>What the brick can read: its instrument, the position, the portfolio.</summary>
    /// <exception cref="InvalidOperationException">The brick is not in a strategy yet.</exception>
    protected BrickSite Site
        => _site ?? throw new InvalidOperationException($"{this} is not part of a strategy yet.");

    /// <summary>
    /// Tells the bricks and the indicators this one relies on, with <see cref="BrickSite.Use(Brick)"/>: they are then
    /// kept up to date before it.
    /// </summary>
    protected internal virtual void Connect(BrickSite site)
    {
    }

    /// <summary>A bar is over; called once for each bar, after the bricks and the indicators this one relies on.</summary>
    protected internal virtual void Update(in Bar bar)
    {
    }

    /// <summary>The name of the brick, as the journal of the strategy shows it.</summary>
    public override string ToString()
        => GetType().Name;

    /// <summary>Places the brick; returns false when it was already there.</summary>
    /// <exception cref="InvalidOperationException">It already serves another instrument.</exception>
    internal bool PlaceIn(BrickSite site)
    {
        if (ReferenceEquals(_site, site))
        {
            return false;
        }

        if (_site is not null)
        {
            throw new InvalidOperationException(
                $"The same {this} is used for {_site.Instrument.Symbol} and for {site.Instrument.Symbol}: create it in Compose.");
        }

        _site = site;
        return true;
    }
}
