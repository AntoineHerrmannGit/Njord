using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Execution.Orders;

namespace Njord.Execution.Tests.Orders;

/// <summary>
/// A share traded by lots of 10 and ticks of 0.01, from 14:30 to 21:00 UTC on December 21st to 23rd, 2026, and a
/// future that stops trading on the 22nd at 18:00.
/// </summary>
internal static class OrderSamples
{
    public static readonly InstrumentId Share = new(3);
    public static readonly InstrumentId Future = new(5);

    public static readonly TickTableSet Ticks = new([TickTable.Constant(new TickSize(Dollars(0.01m)))]);
    public static readonly TradingSessionSet Sessions = new([[Session(21), Session(22), Session(23)]]);
    public static readonly InstrumentSpecTable Specs = new([Spec(Share, 10m, 1m, Timestamp.MaxValue), Spec(Future, 1m, 50m, At(22, 18))]);

    public static OrderChecker Checker()
        => new(Specs, Ticks, Sessions);

    public static Timestamp At(int day, int hour, int minute = 0)
        => Timestamp.FromDateTime(new DateTime(2026, 12, day, hour, minute, 0, DateTimeKind.Utc));

    public static Price Dollars(decimal price)
        => Price.FromDecimal(price);

    public static Quantity Units(decimal quantity)
        => Quantity.FromDecimal(quantity);

    private static SessionWindow Session(int day)
        => new(At(day, 14, 30), At(day, 21));

    private static InstrumentSpec Spec(InstrumentId id, decimal lot, decimal pointValue, Timestamp tradableUntil)
    {
        Assert.True(Multiplier.TryFromDecimal(pointValue, out var multiplier));
        return new InstrumentSpec(
            id, new Venue("XNYS"), new Currency("USD"), AssetClass.Equity, QuoteConvention.Price, new TickTableId(0), new TradingCalendarId(0),
            Units(lot), multiplier, tradableUntil, InstrumentId.None, Price.Undefined, OptionRight.None, ExerciseStyle.None, Currency.None, Currency.None);
    }
}
