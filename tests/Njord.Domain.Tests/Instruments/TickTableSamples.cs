using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Domain.Tests.Instruments;

/// <summary>Sample tick tables for tests.</summary>
internal static class TickTableSamples
{
    /// <summary>A banded table in the style of MiFID II tables.</summary>
    public static TickTable Banded()
        => new(
            "SAMPLE-BANDED",
            [
                Band(0m, 0.0001m),
                Band(1m, 0.0005m),
                Band(5m, 0.001m),
                Band(10m, 0.005m),
                Band(50m, 0.01m),
                Band(100m, 0.05m),
            ]);

    public static TickTable Cent()
        => TickTable.Constant(Tick(0.01m));

    public static TickBand Band(decimal from, decimal tick)
        => new(Price.FromDecimal(from), Tick(tick));

    public static TickSize Tick(decimal increment)
        => new(Price.FromDecimal(increment));

    public static Price P(decimal value)
        => Price.FromDecimal(value);
}
