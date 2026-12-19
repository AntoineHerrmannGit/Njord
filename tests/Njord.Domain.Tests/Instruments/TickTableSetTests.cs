using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using static Njord.Domain.Tests.Instruments.TickTableSamples;

namespace Njord.Domain.Tests.Instruments;

public sealed class TickTableSetTests
{
    private static readonly TickTableId _cent = new(0);
    private static readonly TickTableId _banded = new(1);
    private readonly TickTableSet _set = new([Cent(), Banded()]);

    [Fact]
    public void Each_table_keeps_its_own_bands()
    {
        Assert.Equal(2, _set.Count);
        Assert.True(_set.TryGetTick(_cent, P(250m), out var centTick));
        Assert.True(_set.TryGetTick(_banded, P(250m), out var bandedTick));
        Assert.Equal(Tick(0.01m), centTick);
        Assert.Equal(Tick(0.05m), bandedTick);
    }

    [Fact]
    public void Price_on_the_grid_depends_on_its_band()
    {
        Assert.True(_set.IsOnTick(_banded, P(9.999m)));
        Assert.False(_set.IsOnTick(_banded, P(10.001m)));
        Assert.True(_set.IsOnTick(_banded, P(10.005m)));
        Assert.True(_set.IsOnTick(_cent, P(-37.63m)));
        Assert.False(_set.IsOnTick(_banded, P(-0.0001m)));
        Assert.False(_set.IsOnTick(_cent, Price.Undefined));
    }

    [Fact]
    public void Rounding_uses_the_tick_of_the_band_and_never_jumps_over_a_threshold()
    {
        Assert.True(_set.TryRoundDown(_banded, P(10.0049m), out var down));
        Assert.True(_set.TryRoundUp(_banded, P(9.9991m), out var up));
        Assert.True(_set.TryRoundDown(_cent, P(-37.635m), out var negativeDown));

        Assert.Equal(P(10m), down);
        Assert.Equal(P(10m), up);
        Assert.Equal(P(-37.64m), negativeDown);
        Assert.False(_set.TryRoundUp(_banded, P(-1m), out _));
    }

    [Fact]
    public void Offset_crosses_thresholds_with_the_tick_of_each_band()
    {
        Assert.True(_set.TryOffset(_banded, P(9.998m), 3, out var up));
        Assert.True(_set.TryOffset(_banded, P(10.005m), -3, out var down));
        Assert.True(_set.TryOffset(_cent, P(0.01m), -2, out var negative));

        Assert.Equal(P(10.005m), up);
        Assert.Equal(P(9.998m), down);
        Assert.Equal(P(-0.01m), negative);
    }

    [Fact]
    public void Offset_is_refused_off_the_grid_or_below_zero_on_a_banded_table()
    {
        Assert.False(_set.TryOffset(_banded, P(10.001m), 1, out var offGrid));
        Assert.False(_set.TryOffset(_banded, P(0.0001m), -2, out var belowZero));

        Assert.Equal(P(10.001m), offGrid);
        Assert.Equal(P(0.0001m), belowZero);
        Assert.True(_set.TryOffset(_banded, P(0.0001m), -1, out var zero));
        Assert.Equal(Price.Zero, zero);
    }

    [Fact]
    public void Zero_offset_keeps_the_price()
    {
        Assert.True(_set.TryOffset(_banded, P(42m), 0, out var moved));
        Assert.Equal(P(42m), moved);
    }

    [Fact]
    public void Operations_do_not_allocate()
    {
        var price = P(9.998m);
        _ = _set.TryOffset(_banded, price, 3, out _);
        var before = GC.GetAllocatedBytesForCurrentThread();

        var onTick = 0;
        for (var iteration = 0; iteration < 10_000; iteration++)
        {
            if (_set.IsOnTick(_banded, price) && _set.TryRoundUp(_banded, price, out _) && _set.TryOffset(_banded, price, 3, out _))
            {
                onTick++;
            }
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(10_000, onTick);
    }

    [Fact]
    public void Empty_set_has_no_table()
    {
        Assert.Equal(0, TickTableSet.Empty.Count);
    }
}
