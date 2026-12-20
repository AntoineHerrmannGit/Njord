using Njord.Bus.Sockets;
using Njord.Serialization;

namespace Njord.Bus.Tests.Sockets;

public sealed class BusCatalogSetTests
{
    private static readonly BusCatalogIdentity _contracts = new("Njord.Contracts", 0x1111UL);
    private static readonly BusCatalogIdentity _strategies = new("Njord.Strategies", 0x2222UL);

    [Fact]
    public void Catalogs_always_include_the_bus_protocol_and_are_ordered_by_name()
    {
        // When
        var set = new BusCatalogSet([_strategies, _contracts]);

        // Then
        Assert.Equal(["Njord.Bus", "Njord.Contracts", "Njord.Strategies"], set.Catalogs.Select(catalog => catalog.Name));
        Assert.Equal(Njord.Bus.BusContractCatalog.Identity, set.Catalogs[0]);
    }

    [Fact]
    public void Catalog_declared_twice_is_rejected()
        => Assert.Throws<ArgumentException>(() => new BusCatalogSet([_contracts, new BusCatalogIdentity("Njord.Contracts", 0x3333UL)]));

    [Fact]
    public void Same_catalogs_have_no_difference()
        => Assert.Null(new BusCatalogSet([_contracts, _strategies]).DescribeDifferences(new BusCatalogSet([_strategies, _contracts])));

    [Fact]
    public void Every_difference_is_described()
    {
        // Given a router with contracts and strategies, a process with other contracts and an unknown catalog
        var router = new BusCatalogSet([_contracts, _strategies]);
        var process = new BusCatalogSet([new BusCatalogIdentity("Njord.Contracts", 0x9999UL), new BusCatalogIdentity("Njord.Risk", 0x4444UL)]);

        // When
        var differences = router.DescribeDifferences(process);

        // Then
        Assert.NotNull(differences);
        Assert.Contains("Njord.Contracts differs: process 0000000000009999, router 0000000000001111", differences, StringComparison.Ordinal);
        Assert.Contains("Njord.Strategies is missing in the process", differences, StringComparison.Ordinal);
        Assert.Contains("Njord.Risk is unknown to the router", differences, StringComparison.Ordinal);
    }
}
