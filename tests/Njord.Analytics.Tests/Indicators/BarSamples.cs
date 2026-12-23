using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Analytics.Tests.Indicators;

/// <summary>Forty daily bars, drawn once at random: a rise, then a fall.</summary>
internal static class BarSamples
{
    private static readonly (decimal Open, decimal High, decimal Low, decimal Close, decimal Volume)[] _days =
    [
        (99.52m, 101.19m, 98.67m, 100.51m, 1600m),
        (100.81m, 102.58m, 100.17m, 101.71m, 1600m),
        (100.97m, 101.39m, 100.68m, 101.18m, 3200m),
        (100.43m, 102.42m, 99.44m, 101.42m, 1400m),
        (100.59m, 103.03m, 100.33m, 102.14m, 3300m),
        (102.63m, 105.76m, 102.37m, 104.97m, 1900m),
        (104.94m, 106.85m, 104.51m, 106.29m, 2800m),
        (107.07m, 108.49m, 106.72m, 107.83m, 4300m),
        (108.43m, 111.65m, 107.88m, 110.96m, 1300m),
        (110.84m, 112.60m, 110.55m, 112.06m, 1600m),
        (112.11m, 112.57m, 110.29m, 110.90m, 3000m),
        (111.68m, 112.67m, 111.11m, 112.12m, 1700m),
        (112.52m, 112.95m, 110.06m, 110.69m, 3400m),
        (110.47m, 112.57m, 110.43m, 111.64m, 1400m),
        (111.64m, 113.15m, 111.39m, 112.70m, 3100m),
        (113.17m, 113.93m, 111.60m, 111.95m, 5000m),
        (112.66m, 113.38m, 111.93m, 112.07m, 5000m),
        (112.28m, 113.68m, 111.66m, 113.47m, 4200m),
        (113.87m, 114.45m, 111.00m, 111.57m, 1600m),
        (111.16m, 111.84m, 109.39m, 109.50m, 1900m),
        (108.83m, 109.43m, 107.71m, 108.52m, 4900m),
        (107.60m, 107.94m, 107.25m, 107.34m, 500m),
        (106.59m, 107.00m, 104.76m, 105.67m, 4100m),
        (105.86m, 106.33m, 103.38m, 103.75m, 700m),
        (102.76m, 103.26m, 101.00m, 101.97m, 3800m),
        (102.62m, 102.83m, 100.46m, 101.26m, 2900m),
        (101.26m, 104.14m, 101.00m, 103.40m, 4800m),
        (104.05m, 104.47m, 102.41m, 102.65m, 2000m),
        (102.83m, 103.47m, 102.08m, 102.51m, 2500m),
        (102.31m, 103.07m, 99.65m, 100.25m, 500m),
        (100.56m, 101.01m, 98.63m, 99.62m, 2900m),
        (99.29m, 99.72m, 98.13m, 98.27m, 800m),
        (97.49m, 99.41m, 97.19m, 99.19m, 2900m),
        (98.77m, 98.87m, 97.55m, 98.04m, 4200m),
        (98.79m, 101.38m, 98.25m, 101.34m, 1300m),
        (102.28m, 102.45m, 99.14m, 100.03m, 1300m),
        (100.83m, 103.80m, 100.15m, 102.89m, 1000m),
        (102.85m, 103.19m, 101.45m, 102.25m, 1800m),
        (101.34m, 102.17m, 99.81m, 100.05m, 3300m),
        (99.44m, 99.49m, 98.39m, 98.94m, 800m),
    ];

    public static IReadOnlyList<Bar> Bars { get; } = _days
        .Select((day, index) => Bar(index, day.Open, day.High, day.Low, day.Close, day.Volume))
        .ToList();

    public static Bar Bar(int day, decimal open, decimal high, decimal low, decimal close, decimal volume)
        => new(
            new InstrumentId(1),
            BarPeriod.OneDay,
            Timestamp.UnixEpoch + TimeSpanNs.FromSeconds(86_400L * day),
            Price.FromDecimal(open),
            Price.FromDecimal(high),
            Price.FromDecimal(low),
            Price.FromDecimal(close),
            Quantity.FromDecimal(volume));

    /// <summary>The same bar after a split: prices divided by <paramref name="ratio"/>, volume multiplied by it.</summary>
    public static Bar AfterSplit(Bar bar, decimal ratio)
        => new(
            bar.Instrument,
            bar.Period,
            bar.Start,
            Price.FromDecimal(bar.Open.ToDecimal() / ratio),
            Price.FromDecimal(bar.High.ToDecimal() / ratio),
            Price.FromDecimal(bar.Low.ToDecimal() / ratio),
            Price.FromDecimal(bar.Close.ToDecimal() / ratio),
            Quantity.FromDecimal(bar.Volume.ToDecimal() * ratio));
}
