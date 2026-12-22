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
    public async Task<ProviderCode?> FindCodeAsync(InstrumentId instrument, DataSource source, DateOnly day, CancellationToken cancellationToken)
    {
        var code = await _resolver.FindCodeAsync(instrument, IdentifierScheme.ForSource(source), day, cancellationToken).ConfigureAwait(false);
        if (code is null)
        {
            return null;
        }

        var symbol = await _resolver.FindSymbolAsync(instrument, day, cancellationToken).ConfigureAwait(false);
        return new ProviderCode(code, symbol?.Class ?? NjordSymbolClass.None);
    }
}
