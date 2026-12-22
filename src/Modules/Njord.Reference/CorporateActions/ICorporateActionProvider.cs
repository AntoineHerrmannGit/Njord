using Njord.Composition;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference.CorporateActions;

/// <summary>
/// A provider of corporate actions (DATA-10), such as Massive. One per source, reached through
/// <see cref="IServiceFactory{TKey, TService}"/>.
/// </summary>
public interface ICorporateActionProvider : IKeyedService<DataSource>
{
    /// <summary>The source, whose name is the scheme of its codes.</summary>
    DataSource Source { get; }

    /// <summary>
    /// Every action the source lists for <paramref name="instrument"/>, past and announced, under each code it had
    /// there, recorded at <paramref name="recordedAt"/>; at most one of a kind on an ex-date.
    /// </summary>
    Task<CorporateActionLookup> FetchAsync(InstrumentEntry instrument, Timestamp recordedAt, CancellationToken cancellationToken);
}
