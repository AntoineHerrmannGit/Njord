using Njord.Domain.Numerics;

namespace Njord.Business.Tests.Numerics;

/// <summary>Prices, quantities and notionals are exact: no floating-point drift in orders, fills or risk checks.</summary>
public sealed class FixedPointTradingTests
{
    private static readonly TickSize _cent = new(Price.FromDecimal(0.01m));

    [Fact]
    public void Limit_price_off_the_tick_is_detected_and_rounded_to_a_valid_price()
    {
        // Given an instrument quoted in cents and a strategy computing a limit price of 101.237
        var computed = Price.FromDouble(101.237);

        // When the order price is validated against the tick size
        var onTick = _cent.IsOnTick(computed);

        // Then it is rejected as such, and a buy limit is rounded down to 101.23 (never paying more than computed)
        Assert.False(onTick);
        Assert.Equal(Price.FromDecimal(101.23m), _cent.RoundDown(computed));
    }

    [Fact]
    public void Filling_an_order_in_tenths_ends_exactly_at_the_order_quantity()
    {
        // Given an order of 1 unit
        var ordered = Quantity.FromDecimal(1m);
        var filled = Quantity.Zero;

        // When it is filled in ten fills of 0.1, where binary floating point would drift
        for (var fill = 0; fill < 10; fill++)
        {
            filled += Quantity.FromDecimal(0.1m);
        }

        // Then the order is exactly filled, with nothing left
        Assert.Equal(ordered, filled);
        Assert.Equal(Quantity.Zero, ordered - filled);
    }

    [Fact]
    public void Order_exactly_at_the_notional_limit_is_accepted_and_one_tick_above_is_not()
    {
        // Given a notional limit of 1 000 000 and an order of 10 000 at 100
        var limit = Notional.FromDecimal(1_000_000m);
        var quantity = Quantity.FromDecimal(10_000m);
        var price = Price.FromDecimal(100m);

        // When the order notional is checked at that price and one cent higher
        var atLimit = Notional.Of(price, quantity);
        var aboveLimit = Notional.Of(price + _cent.Increment, quantity);

        // Then the boundary is exact: the first passes, the second breaches the limit
        Assert.True(atLimit <= limit);
        Assert.False(aboveLimit <= limit);
    }

    [Fact]
    public void Market_order_has_no_limit_price()
    {
        // Given a market order, which carries no limit price
        var limit = Price.Undefined;

        // When the limit is inspected
        var hasLimit = limit.IsDefined;

        // Then it is reported as absent, distinct from a limit at zero (valid on some markets)
        Assert.False(hasLimit);
        Assert.True(Price.Zero.IsDefined);
    }
}
