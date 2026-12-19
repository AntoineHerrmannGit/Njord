using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Engine.Instruments;
using static Njord.Engine.Tests.Instruments.EngineSamples;

namespace Njord.Engine.Tests.Instruments;

public sealed class InstrumentSpecTableTests
{
    private readonly InstrumentSpecTable _table = TradableUniverse.Build(
        [Share(12), Share(1842), Share(305)], TradingDay, TradingDay).Specs;

    [Fact]
    public void Slots_are_dense_in_insertion_order()
    {
        Assert.Equal(3, _table.Count);
        Assert.True(_table.TryGetSlot(new InstrumentId(12), out var first));
        Assert.True(_table.TryGetSlot(new InstrumentId(1842), out var second));
        Assert.True(_table.TryGetSlot(new InstrumentId(305), out var third));
        Assert.Equal([0, 1, 2], new[] { first, second, third });
    }

    [Fact]
    public void Slot_gives_the_spec_of_the_instrument()
    {
        Assert.True(_table.TryGetSlot(new InstrumentId(1842), out var slot));

        Assert.Equal(new InstrumentId(1842), _table[slot].Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(5_000)]
    [InlineData(-1)]
    public void Instrument_outside_the_table_has_no_slot(int id)
    {
        Assert.False(_table.TryGetSlot(new InstrumentId(id), out var slot));
        Assert.Equal(-1, slot);
    }

    [Fact]
    public void Empty_table_has_no_instrument()
    {
        Assert.Equal(0, InstrumentSpecTable.Empty.Count);
        Assert.False(InstrumentSpecTable.Empty.TryGetSlot(new InstrumentId(1), out _));
    }

    [Fact]
    public void Lookup_does_not_allocate()
    {
        var id = new InstrumentId(305);
        var lotSizes = Quantity.Zero;
        _ = _table.TryGetSlot(id, out _);
        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var iteration = 0; iteration < 10_000; iteration++)
        {
            if (_table.TryGetSlot(id, out var slot))
            {
                lotSizes += _table[slot].LotSize;
            }
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.True(lotSizes.IsPositive);
    }
}
