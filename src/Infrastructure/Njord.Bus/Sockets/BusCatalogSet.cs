using Njord.Serialization;

namespace Njord.Bus.Sockets;

/// <summary>
/// The contracts a process speaks on the bus: its generated catalogs, always including the messages of the bus protocol.
/// The router accepts a process only when both declare exactly the same catalogs (docs/04-protocole-bus.md §9.5).
/// </summary>
public sealed class BusCatalogSet
{
    /// <summary>Declares the catalogs of a process; the catalog of the bus protocol is added if missing.</summary>
    /// <param name="catalogs">The <c>BusContractCatalog.Identity</c> of each contracts assembly the process uses.</param>
    /// <exception cref="ArgumentException">Two catalogs have the same name.</exception>
    public BusCatalogSet(IEnumerable<BusCatalogIdentity> catalogs)
        : this(catalogs, includeBusProtocol: true)
    {
    }

    private BusCatalogSet(IEnumerable<BusCatalogIdentity> catalogs, bool includeBusProtocol)
    {
        ArgumentNullException.ThrowIfNull(catalogs);
        var byName = new SortedDictionary<string, BusCatalogIdentity>(StringComparer.Ordinal);
        foreach (var catalog in catalogs)
        {
            ArgumentNullException.ThrowIfNull(catalog);
            if (!byName.TryAdd(catalog.Name, catalog))
            {
                throw new ArgumentException($"The catalog '{catalog.Name}' is declared twice.", nameof(catalogs));
            }
        }

        if (includeBusProtocol)
        {
            byName.TryAdd(BusContractCatalog.Identity.Name, BusContractCatalog.Identity);
        }

        Catalogs = [.. byName.Values];
    }

    /// <summary>The catalogs exactly as another process declared them, without adding any.</summary>
    /// <exception cref="ArgumentException">Two catalogs have the same name.</exception>
    internal static BusCatalogSet AsDeclared(IEnumerable<BusCatalogIdentity> catalogs)
        => new(catalogs, includeBusProtocol: false);

    /// <summary>The catalogs, ordered by name.</summary>
    public IReadOnlyList<BusCatalogIdentity> Catalogs { get; }

    /// <summary>
    /// What differs between these catalogs, the router's, and <paramref name="client"/>'s: null when they are the same.
    /// </summary>
    public string? DescribeDifferences(BusCatalogSet client)
    {
        ArgumentNullException.ThrowIfNull(client);
        var differences = new List<string>();
        var clientByName = client.Catalogs.ToDictionary(catalog => catalog.Name, StringComparer.Ordinal);
        foreach (var catalog in Catalogs)
        {
            if (!clientByName.Remove(catalog.Name, out var clientCatalog))
            {
                differences.Add($"{catalog.Name} is missing in the process");
            }
            else if (clientCatalog.Fingerprint != catalog.Fingerprint)
            {
                differences.Add($"{catalog.Name} differs: process {clientCatalog.Fingerprint:X16}, router {catalog.Fingerprint:X16}");
            }
        }

        foreach (var unknown in clientByName.Values.OrderBy(catalog => catalog.Name, StringComparer.Ordinal))
        {
            differences.Add($"{unknown.Name} is unknown to the router");
        }

        if (differences.Count == 0)
        {
            return null;
        }

        return "The contracts of the process differ from the router's: " + string.Join("; ", differences) + ".";
    }

    /// <summary>The catalogs, e.g. <c>Njord.Bus#..., Njord.Contracts#...</c>.</summary>
    public override string ToString()
        => string.Join(", ", Catalogs);
}
