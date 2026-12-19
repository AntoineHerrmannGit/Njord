using Njord.Domain.Chains;

namespace Njord.Domain.Tests.Chains;

public sealed class MonthCycleTests
{
    [Fact]
    public void Quarterly_cycle_holds_march_june_september_december()
    {
        Assert.True(MonthCycle.Quarterly.Contains(3));
        Assert.False(MonthCycle.Quarterly.Contains(4));
        Assert.Equal("HMUZ", MonthCycle.Quarterly.ToString());
    }

    [Fact]
    public void Cycle_is_written_with_month_codes()
    {
        var gold = MonthCycle.FromCodes("GJMQVZ");

        Assert.True(gold.Contains(2));
        Assert.False(gold.Contains(3));
        Assert.Equal("FGHJKMNQUVXZ", MonthCycle.All.ToString());
        Assert.False(MonthCycle.All.Contains(13));
        Assert.Throws<ArgumentException>(() => MonthCycle.FromCodes("HMA"));
    }
}
