namespace Njord.Serialization.Tests.Samples;

/// <summary>Sample message values shared by the tests.</summary>
internal static class SampleMessages
{
    public static EveryShape EveryShape()
        => new(
            Flag: true,
            Octet: 200,
            SignedByte: -100,
            Small: -30_000,
            UnsignedSmall: 60_000,
            Character: 'é',
            Count: -123_456,
            UnsignedCount: 4_000_000_000,
            Ratio: 1.5f,
            Big: long.MinValue,
            UnsignedBig: ulong.MaxValue,
            Weight: -0.125,
            Amount: 1_234.5678m,
            Identifier: new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"),
            Wide: Int128.MinValue,
            UnsignedWide: UInt128.MaxValue,
            Date: new DateOnly(2026, 12, 18),
            Time: new TimeOnly(15, 30, 45),
            Duration: TimeSpan.FromMilliseconds(1_500),
            Name: "Njord – bus ⚓",
            Comment: null,
            Side: Side.Sell,
            Optional: 42,
            MaybeLeg: new Leg("front", 1m, Side.Buy, null),
            Legs: [new Leg("near", 0.5m, Side.Buy, new DateOnly(2027, 3, 19)), new Leg("far", -0.5m, Side.Sell, null)],
            Numbers: [1, -2, 3],
            Table: [["a", null], [], ["b"]],
            Position: new Point(10, -20),
            Ticker: new Ticker("ESZ6"),
            Inner: new Heartbeat());
}
