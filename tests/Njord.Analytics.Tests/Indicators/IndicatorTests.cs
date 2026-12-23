using Njord.Analytics.Indicators;

namespace Njord.Analytics.Tests.Indicators;

public sealed class IndicatorTests
{
    /// <summary>Two results computed in another order differ by a few roundings.</summary>
    private const double Tolerance = 1e-9;

    /// <summary>
    /// The expected values were computed apart, with the pandas library of Python, from the definition of each indicator:
    /// the number of bars before the first value, this value, and that of the last bar.
    /// </summary>
    public static TheoryData<string, int, double, double> References
        => new()
        {
            { "Sma", 5, 101.392, 100.832 },
            { "Ema", 5, 101.392, 100.27520429749838 },
            { "Wma", 5, 101.59, 100.49733333333333 },
            { "StandardDeviation", 5, 0.544844932067825, 1.4886557694781608 },
            { "Skewness", 5, -0.30291576872380405, 0.23042105855359918 },
            { "Highest", 5, 103.03, 103.8 },
            { "Lowest", 5, 98.67, 98.39 },
            { "RateOfChange", 6, 0.04437369415978498, -0.023682652457075237 },
            { "ZScore", 5, 1.3728676839502578, -1.2709452640372494 },
            { "Rsi", 15, 83.07107976125886, 42.09978073379024 },
            { "Macd", 34, -2.604062870865974, -1.8925899855845785 },
            { "Macd.Signal", 34, -1.8982783739747096, -1.9684838697593054 },
            { "Macd.Histogram", 34, -0.7057844968912643, 0.07589388417472698 },
            { "Bollinger", 20, 108.284, 101.897 },
            { "Bollinger.Upper", 20, 117.23522203947593, 107.46639889036511 },
            { "Bollinger.Lower", 20, 99.33277796052406, 96.3276011096349 },
            { "Atr", 14, 2.482142857142853, 2.4141114482679216 },
            { "Adx", 28, 36.54924919899987, 24.521049340088254 },
            { "Adx.Up", 15, 36.0400117681672, 19.290437342845717 },
            { "Adx.Down", 15, 7.502206531332748, 26.65352633513631 },
            { "Stochastic", 16, 86.33540372670805, 24.038461538461533 },
            { "Stochastic.Signal", 16, 91.29315284925372, 44.27655677655678 },
            { "Vwap", 1, 100.12333333333333, 105.74427716849452 },
            { "Twap", 1, 100.12333333333333, 105.10641666666666 },
            { "OnBalanceVolume", 1, 0d, -11500d },
        };

    public static TheoryData<string> Names
        => new(References.Select(reference => reference.Data.Item1));

    [Theory]
    [MemberData(nameof(References))]
    public void Values_match_an_independent_computation(string name, int barsNeeded, double first, double last)
    {
        var (indicator, read) = Create(name);
        var values = new List<double>();

        foreach (var bar in BarSamples.Bars)
        {
            indicator.Update(in bar);
            values.Add(read());
        }

        Assert.All(values.Take(barsNeeded - 1), value => Assert.True(double.IsNaN(value)));
        Assert.Equal(first, values[barsNeeded - 1], Tolerance);
        Assert.Equal(last, values[^1], Tolerance);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Split_changes_nothing_once_the_history_is_restated(string name)
    {
        // At each possible day of the split, during the warm-up and after it.
        for (var splitDay = 1; splitDay < BarSamples.Bars.Count; splitDay++)
        {
            var (split, readSplit) = Create(name);
            var (adjusted, readAdjusted) = Create(name);
            for (var day = 0; day < BarSamples.Bars.Count; day++)
            {
                var bar = BarSamples.Bars[day];
                var barAfter = BarSamples.AfterSplit(bar, 4m);
                if (day == splitDay)
                {
                    split.Rescale(0.25, 4d);
                    Assert.Equal(readAdjusted(), readSplit(), Tolerance);
                    Assert.Equal(adjusted.Previous, split.Previous, Tolerance);
                }

                split.Update(day < splitDay ? bar : barAfter);
                adjusted.Update(in barAfter);
            }

            Assert.Equal(readAdjusted(), readSplit(), Tolerance);
        }
    }

    [Fact]
    public void Indicator_is_ready_with_its_first_value_and_keeps_the_previous_one()
    {
        var average = new Sma(2);

        average.Update(1d);
        Assert.False(average.IsReady);
        average.Update(3d);
        Assert.True(average.IsReady);
        Assert.True(double.IsNaN(average.Previous));
        average.Update(5d);

        Assert.Equal((4d, 2d), (average.Value, average.Previous));
    }

    [Fact]
    public void Indicator_of_another_one_waits_until_it_is_ready()
    {
        var strength = new Rsi(2);
        var average = new Sma(2);

        foreach (var value in new[] { 1d, 2d, 3d, 4d })
        {
            strength.Update(value);
            average.Update(strength.Value);
        }

        Assert.Equal(100d, average.Value);
        Assert.True(double.IsNaN(average.Previous));
    }

    [Fact]
    public void Each_input_reads_its_part_of_the_bar()
    {
        var bar = BarSamples.Bar(0, 10m, 16m, 8m, 12m, 500m);
        double Read(BarInput input)
        {
            var indicator = new Sma(1) { Input = input };
            indicator.Update(in bar);
            return indicator.Value;
        }

        Assert.Equal([12d, 10d, 16d, 8d, 12d, 12d, 500d], Enum.GetValues<BarInput>().Select(Read));
    }

    [Fact]
    public void Volume_is_restated_by_its_own_factor()
    {
        var volume = new Sma(1) { Input = BarInput.Volume };
        volume.Update(BarSamples.Bar(0, 10m, 10m, 10m, 10m, 500m));

        volume.Rescale(0.25, 4d);

        Assert.Equal(2_000d, volume.Value);
    }

    [Fact]
    public void Market_that_does_not_move_is_neutral()
    {
        // 0.1 has no exact double: the average of equal values is rounded.
        var flat = BarSamples.Bar(0, 0.1m, 0.1m, 0.1m, 0.1m, 0m);
        Indicator[] indicators = [new ZScore(3), new StandardDeviation(3), new Skewness(3), new Rsi(2), new Stochastic(2, 1), new Adx(2), new Atr(2), new OnBalanceVolume()];
        var average = new Vwap();

        for (var day = 0; day < 6; day++)
        {
            Array.ForEach(indicators, indicator => indicator.Update(in flat));
            average.Update(in flat);
        }

        Assert.Equal([0d, 0d, 0d, 50d, 50d, 0d, 0d, 0d], indicators.Select(indicator => indicator.Value));
        Assert.False(average.IsReady);
    }

    [Fact]
    public void Change_from_zero_has_no_meaning()
    {
        var change = new RateOfChange(1);

        change.Update(0d);
        change.Update(1d);

        Assert.True(change.IsReady);
        Assert.True(double.IsNaN(change.Value));
    }

    [Fact]
    public void Average_price_restarts_with_the_session()
    {
        var average = new Vwap();
        average.Update(BarSamples.Bar(0, 10m, 10m, 10m, 10m, 100m));

        average.Restart();
        Assert.Equal(10d, average.Value);
        average.Update(BarSamples.Bar(1, 20m, 20m, 20m, 20m, 1m));

        Assert.Equal(20d, average.Value);
    }

    [Fact]
    public void Time_without_trade_counts_at_the_last_close()
    {
        // One day at 10, closed at 13, then two days without bar, then one day at 20.
        var average = new Twap();
        average.Update(BarSamples.Bar(0, 10m, 13m, 4m, 13m, 100m));

        average.Update(BarSamples.Bar(3, 20m, 20m, 20m, 20m, 1m));

        Assert.Equal((10d + 13d + 13d + 20d) / 4d, average.Value, Tolerance);
    }

    [Fact]
    public void Time_average_restarts_without_the_time_the_market_was_closed()
    {
        var average = new Twap();
        average.Update(BarSamples.Bar(0, 10m, 10m, 10m, 10m, 100m));

        average.Restart();
        Assert.Equal(10d, average.Value);
        average.Update(BarSamples.Bar(3, 20m, 20m, 20m, 20m, 1m));

        Assert.Equal(20d, average.Value);
    }

    [Fact]
    public void Wrong_settings_are_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Sma(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZScore(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Macd(26, 26));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BollingerBands(20, 0d));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Sma(1).Rescale(0d, 1d));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Sma(1).Rescale(1d, double.NaN));
    }

    private static (Indicator Indicator, Func<double> Read) Create(string name)
    {
        var macd = new Macd();
        var bands = new BollingerBands();
        var trend = new Adx();
        var stochastic = new Stochastic();
        return name switch
        {
            "Macd.Signal" => (macd, () => macd.Signal),
            "Macd.Histogram" => (macd, () => macd.Histogram),
            "Bollinger.Upper" => (bands, () => bands.Upper),
            "Bollinger.Lower" => (bands, () => bands.Lower),
            "Adx.Up" => (trend, () => trend.Up),
            "Adx.Down" => (trend, () => trend.Down),
            "Stochastic.Signal" => (stochastic, () => stochastic.Signal),
            "Macd" => WithValue(macd),
            "Bollinger" => WithValue(bands),
            "Adx" => WithValue(trend),
            "Stochastic" => WithValue(stochastic),
            "Sma" => WithValue(new Sma(5)),
            "Ema" => WithValue(new Ema(5)),
            "Wma" => WithValue(new Wma(5)),
            "StandardDeviation" => WithValue(new StandardDeviation(5)),
            "Skewness" => WithValue(new Skewness(5)),
            "Highest" => WithValue(new Highest(5) { Input = BarInput.High }),
            "Lowest" => WithValue(new Lowest(5) { Input = BarInput.Low }),
            "RateOfChange" => WithValue(new RateOfChange(5)),
            "ZScore" => WithValue(new ZScore(5)),
            "Rsi" => WithValue(new Rsi()),
            "Atr" => WithValue(new Atr()),
            "Vwap" => WithValue(new Vwap()),
            "Twap" => WithValue(new Twap()),
            "OnBalanceVolume" => WithValue(new OnBalanceVolume()),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown indicator."),
        };
    }

    private static (Indicator Indicator, Func<double> Read) WithValue(Indicator indicator)
        => (indicator, () => indicator.Value);
}
