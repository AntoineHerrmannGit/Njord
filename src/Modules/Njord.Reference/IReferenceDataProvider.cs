using Njord.Composition;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Reference;

/// <summary>
/// A provider of reference data (DATA-10), such as Massive: describes the instruments Njord names, so that they can be
/// imported with their codes at the provider. One per source, reached through
/// <see cref="IServiceFactory{TKey, TService}"/>.
/// </summary>
public interface IReferenceDataProvider : IKeyedService<DataSource>
{
    /// <summary>The source, whose name is the scheme of its codes.</summary>
    DataSource Source { get; }

    /// <summary>Describes the instrument named <paramref name="symbol"/> on <paramref name="day"/>.</summary>
    Task<ReferenceLookup> DescribeAsync(NjordSymbol symbol, DateOnly day, CancellationToken cancellationToken);

    /// <summary>Describes every contract of <paramref name="chain"/> the provider lists on <paramref name="day"/>.</summary>
    Task<ReferenceLookup> DescribeChainAsync(NjordChain chain, DateOnly day, CancellationToken cancellationToken);
}
