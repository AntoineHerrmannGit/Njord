using Njord.Analytics.Indicators;

namespace Njord.Strategies.Bricks.Measures;

/// <summary>
/// A number that conditions compare: an indicator, a part of the bar or a constant. An indicator and a number are
/// converted without a word: <c>new IsAbove(new Rsi(), 70)</c>.
/// </summary>
public abstract class Measure : Brick
{
    /// <summary>The number at the last bar; <see cref="double.NaN"/> when there is none yet.</summary>
    public abstract double Value { get; }

    /// <summary>The value of <paramref name="indicator"/>.</summary>
    public static implicit operator Measure(Indicator indicator)
        => Of(indicator);

    /// <summary>Always <paramref name="constant"/>.</summary>
    public static implicit operator Measure(double constant)
        => Of(constant);

    /// <summary>Always <paramref name="constant"/>.</summary>
    public static Measure Of(double constant)
        => new ConstantMeasure(constant);

    /// <summary>A part of the last bar, such as its close.</summary>
    public static Measure Of(BarInput input)
        => new BarMeasure(input);

    /// <summary>The value of <paramref name="indicator"/>.</summary>
    public static Measure Of(Indicator indicator)
        => Of(indicator, source => source.Value);

    /// <summary>Another result of <paramref name="indicator"/>, such as the signal of a MACD.</summary>
    public static Measure Of<TIndicator>(TIndicator indicator, Func<TIndicator, double> read)
        where TIndicator : Indicator
    {
        ArgumentNullException.ThrowIfNull(indicator);
        ArgumentNullException.ThrowIfNull(read);
        return new IndicatorMeasure(indicator, () => read(indicator));
    }

    /// <summary>
    /// The value of <paramref name="indicator"/> before the last bar. A breakout needs it: the highest price of the last
    /// bars includes the current one, which can never exceed it.
    /// </summary>
    public static Measure Before(Indicator indicator)
        => Of(indicator, source => source.Previous);
}
