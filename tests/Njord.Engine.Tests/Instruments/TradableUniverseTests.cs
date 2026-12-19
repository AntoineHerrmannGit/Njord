using Njord.Domain.Instruments;
using Njord.Engine.Instruments;
using static Njord.Engine.Tests.Instruments.EngineSamples;

namespace Njord.Engine.Tests.Instruments;

public sealed class TradableUniverseTests
{
    [Fact]
    public void Rejected_instruments_are_reported_and_the_others_are_kept()
    {
        var universe = TradableUniverse.Build([Share(1), ResearchShare(2), Share(3, Rules(0.0000001m)), Share(4)]);

        Assert.Equal(2, universe.Specs.Count);
        Assert.True(universe.Specs.TryGetSlot(new InstrumentId(1), out _));
        Assert.True(universe.Specs.TryGetSlot(new InstrumentId(4), out _));
        Assert.Equal(
            [InstrumentRejectionReason.NotTradable, InstrumentRejectionReason.UnsupportedMultiplier],
            universe.Rejections.Select(rejection => rejection.Reason));
    }

    [Fact]
    public void Duplicate_instrument_is_rejected_and_the_first_one_is_kept()
    {
        var universe = TradableUniverse.Build([Share(1, Rules(1m)), Share(1, Rules(2m))]);

        Assert.Equal(1, universe.Specs.Count);
        Assert.True(universe.Specs.TryGetSlot(new InstrumentId(1), out var slot));
        Assert.Equal(1m, universe.Specs[slot].Multiplier.ToDecimal());
        Assert.Equal(InstrumentRejectionReason.DuplicateInstrument, Assert.Single(universe.Rejections).Reason);
    }

    [Fact]
    public void Empty_reference_data_gives_an_empty_universe()
    {
        var universe = TradableUniverse.Build([]);

        Assert.Equal(0, universe.Specs.Count);
        Assert.Empty(universe.Rejections);
    }
}
