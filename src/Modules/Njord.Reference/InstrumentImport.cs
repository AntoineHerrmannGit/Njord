using Njord.Composition;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Reference;

/// <summary>
/// Imports instruments from a provider of reference data (DATA-10): a single instrument by its Njord symbol, such as
/// <c>EQ:AAPL.US</c>, or a whole family, such as <c>FUT:ES</c> or <c>OPT:SPXW</c>. What the provider describes is
/// merged into the reference, with its code at the provider; instruments entered by hand are completed, never replaced.
/// </summary>
public sealed class InstrumentImport
{
    private readonly IServiceFactory<DataSource, IReferenceDataProvider> _providers;
    private readonly InstrumentReference _reference;

    /// <summary>Creates the import over the providers registered and the reference of the process.</summary>
    public InstrumentImport(IServiceFactory<DataSource, IReferenceDataProvider> providers, InstrumentReference reference)
    {
        _providers = providers;
        _reference = reference;
    }

    /// <summary>The sources that can describe instruments.</summary>
    public IReadOnlyCollection<DataSource> Sources
        => _providers.Keys;

    /// <summary>Imports what <paramref name="request"/> names, a Njord symbol or a family, as <paramref name="source"/> describes it on <paramref name="day"/>.</summary>
    public async Task<ImportReport> ImportAsync(string request, DataSource source, DateOnly day, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!_providers.TryGet(source, out var provider))
        {
            return ImportReport.Failed($"No provider of reference data for {source}.");
        }

        ReferenceLookup lookup;
        if (NjordSymbol.TryParse(request, out var symbol))
        {
            lookup = await provider.DescribeAsync(symbol, day, cancellationToken).ConfigureAwait(false);
        }
        else if (NjordChain.TryParse(request, out var chain))
        {
            lookup = await provider.DescribeChainAsync(chain, day, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            return ImportReport.Failed(
                $"'{request}' is neither a Njord symbol, such as EQ:AAPL.US or OPT:SPXW.2026-12-18.C.6000, nor a family, such as FUT:ES or OPT:AAPL.US.");
        }

        if (lookup.Failure is not null)
        {
            return ImportReport.Failed(lookup.Failure.Message);
        }

        var instruments = await _reference.MergeAsync(lookup.Descriptions, cancellationToken).ConfigureAwait(false);
        return ImportReport.Done(instruments, lookup.Warnings);
    }
}
