using Njord.Domain.Chains;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using static Njord.Domain.Tests.Chains.ChainSamples;

namespace Njord.Domain.Tests.Chains;

public sealed class OptionChainTests
{
    private static readonly DateOnly _march = new(2027, 3, 19);
    private static readonly DateOnly _june = new(2027, 6, 18);

    private readonly OptionChain _chain = new(
        Underlying,
        [
            Option(101, OptionRight.Call, 105m, _march),
            Option(102, OptionRight.Call, 95m, _march),
            Option(103, OptionRight.Call, 100m, _march),
            Option(104, OptionRight.Put, 100m, _march),
            Option(105, OptionRight.Call, 100m, _june),
        ]);

    [Fact]
    public void Chain_lists_expiries_and_strikes_in_order()
    {
        Assert.Equal([_march, _june], _chain.Expiries);
        Assert.Equal([P(95m), P(100m), P(105m)], _chain.StrikesOn(_march, OptionRight.Call));
        Assert.Equal([P(100m)], _chain.StrikesOn(_march, OptionRight.Put));
    }

    [Fact]
    public void Series_is_found_by_expiry_strike_and_right()
    {
        Assert.True(_chain.TryGet(_march, P(100m), OptionRight.Put, out var put));
        Assert.Equal(new InstrumentId(104), put.Id);
        Assert.False(_chain.TryGet(_june, P(95m), OptionRight.Call, out _));
    }

    [Fact]
    public void At_the_money_series_has_the_nearest_strike_the_lower_one_on_a_tie()
    {
        Assert.True(_chain.TryGetNearestStrike(_march, P(103m), OptionRight.Call, out var nearest));
        Assert.True(_chain.TryGetNearestStrike(_march, P(97.5m), OptionRight.Call, out var tie));

        Assert.Equal(new InstrumentId(101), nearest.Id);
        Assert.Equal(new InstrumentId(102), tie.Id);
        Assert.False(_chain.TryGetNearestStrike(_june, P(100m), OptionRight.Put, out _));
    }

    [Fact]
    public void First_expiry_on_or_after_a_day()
    {
        Assert.True(_chain.TryGetExpiryOnOrAfter(new DateOnly(2027, 3, 20), out var expiry));
        Assert.Equal(_june, expiry);
        Assert.False(_chain.TryGetExpiryOnOrAfter(new DateOnly(2027, 6, 19), out _));
    }

    [Fact]
    public void Chain_holds_distinct_options_on_its_underlying()
    {
        Assert.Throws<ArgumentException>(() => new OptionChain(Underlying, [Option(110, OptionRight.Call, 100m, _march, underlying: 8)]));
        Assert.Throws<ArgumentException>(() => new OptionChain(Underlying, [March]));
        Assert.Throws<ArgumentException>(
            () => new OptionChain(Underlying, [Option(111, OptionRight.Call, 100m, _march), Option(112, OptionRight.Call, 100m, _march)]));
    }
}
