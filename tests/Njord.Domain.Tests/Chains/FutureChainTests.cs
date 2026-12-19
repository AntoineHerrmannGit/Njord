using Njord.Domain.Chains;
using Njord.Domain.Instruments.Terms;
using static Njord.Domain.Tests.Chains.ChainSamples;

namespace Njord.Domain.Tests.Chains;

public sealed class FutureChainTests
{
    private readonly FutureChain _chain = new([September, March, June, April]);

    [Fact]
    public void Contracts_are_ordered_by_last_trading_date()
    {
        Assert.Equal("ES", _chain.ProductCode);
        Assert.Equal([March, April, June, September], _chain.Contracts);
        Assert.Equal([March, June, September], _chain.ContractsIn(MonthCycle.Quarterly));
    }

    [Fact]
    public void Front_contract_is_the_first_still_trading()
    {
        Assert.True(_chain.TryGetFront(new DateOnly(2027, 3, 19), MonthCycle.All, out var lastDay));
        Assert.True(_chain.TryGetFront(new DateOnly(2027, 3, 22), MonthCycle.Quarterly, out var afterExpiry));

        Assert.Equal(March, lastDay);
        Assert.Equal(June, afterExpiry);
        Assert.False(_chain.TryGetFront(new DateOnly(2027, 9, 20), MonthCycle.All, out _));
    }

    [Fact]
    public void Chain_holds_futures_of_one_product()
    {
        Assert.Throws<ArgumentException>(() => new FutureChain([]));
        Assert.Throws<ArgumentException>(() => new FutureChain([March, Future(20, 2027, 6, 18, product: "NQ")]));
        Assert.Throws<ArgumentException>(() => new FutureChain([March, Option(30, OptionRight.Call, 100m, new DateOnly(2027, 3, 19))]));
        Assert.Throws<ArgumentException>(() => new FutureChain([March, Future(21, 2027, 3, 19)]));
    }
}
