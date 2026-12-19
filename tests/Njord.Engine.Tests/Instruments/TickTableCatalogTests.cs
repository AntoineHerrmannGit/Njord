using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Engine.Instruments;

namespace Njord.Engine.Tests.Instruments;

public sealed class TickTableCatalogTests
{
    private static readonly TickTable _cent = TickTable.Constant(new TickSize(Price.FromDecimal(0.01m)));
    private static readonly TickTable _quarter = TickTable.Constant(new TickSize(Price.FromDecimal(0.25m)));

    [Fact]
    public void Equal_tables_get_the_same_identifier()
    {
        var catalog = new TickTableCatalog();

        var first = catalog.Register(_cent);
        var second = catalog.Register(_quarter);
        var again = catalog.Register(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))));

        Assert.Equal(new TickTableId(0), first);
        Assert.Equal(new TickTableId(1), second);
        Assert.Equal(first, again);
    }

    [Fact]
    public void Built_set_holds_each_registered_table_once()
    {
        var catalog = new TickTableCatalog();
        var cent = catalog.Register(_cent);
        var quarter = catalog.Register(_quarter);
        catalog.Register(_cent);

        var set = catalog.Build();

        Assert.Equal(2, set.Count);
        Assert.True(set.IsOnTick(cent, Price.FromDecimal(1.01m)));
        Assert.False(set.IsOnTick(quarter, Price.FromDecimal(1.01m)));
    }
}
