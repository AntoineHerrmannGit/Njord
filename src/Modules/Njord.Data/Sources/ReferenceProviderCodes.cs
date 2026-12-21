using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Reference;

namespace Njord.Data.Sources;

/// <summary>
/// The codes of the providers kept in the instrument reference, each source being a scheme of its own: the code of an
/// instrument at <c>MASSIVE</c> is its identifier of the scheme <c>MASSIVE</c>, such as <c>I:SPX</c>.
/// </summary>
public sealed class ReferenceProviderCodes : IProviderCodes
{
    private readonly IInstrumentResolver _resolver;

    /// <summary>Creates the codes read from <paramref name="resolver"/>.</summary>
    public ReferenceProviderCodes(IInstrumentResolver resolver)
    {
        _resolver = resolver;
    }

    /// <inheritdoc />
    public Task<string?> FindCodeAsync(InstrumentId instrument, DataSource source, DateOnly day, CancellationToken cancellationToken)
        => _resolver.FindCodeAsync(instrument, IdentifierScheme.ForSource(source), day, cancellationToken);
}
