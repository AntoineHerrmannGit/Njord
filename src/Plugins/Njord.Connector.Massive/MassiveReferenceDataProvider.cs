using Njord.Composition;
using Njord.Connector.Massive.Reference;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Reference;

namespace Njord.Connector.Massive;

/// <summary>
/// Reference data of Massive (DATA-10): describes the shares and funds of the United States with their ticker history,
/// the indices, the currency pairs, the futures and the options that Njord names, one by its symbol or a whole family,
/// through the <see cref="MassiveConnection"/> of the plugin. Each class needs its plan at Massive; a class the plan
/// lacks is refused, saying so.
/// </summary>
public sealed class MassiveReferenceDataProvider : IReferenceDataProvider
{
    private readonly MassiveConnection _connection;

    /// <summary>Creates the provider over the access to Massive shared by the plugin.</summary>
    public MassiveReferenceDataProvider(MassiveConnection connection)
    {
        _connection = connection;
    }

    /// <inheritdoc />
    public DataSource Source
        => _connection.Options.Source;

    /// <inheritdoc />
    DataSource IKeyedService<DataSource>.Key
        => Source;

    /// <inheritdoc />
    public async Task<ReferenceLookup> DescribeAsync(NjordSymbol symbol, DateOnly day, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var apiKey = await _connection.FindApiKeyAsync(cancellationToken).ConfigureAwait(false);
        if (apiKey is null)
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.Unauthorized, _connection.MissingKeyMessage);
        }

        var calls = new MassiveReferenceCalls(_connection, apiKey);
        switch (symbol.Class)
        {
            case NjordSymbolClass.Equity:
            case NjordSymbolClass.Etf:
                return await MassiveShareReference.DescribeAsync(calls, symbol, day, cancellationToken).ConfigureAwait(false);
            case NjordSymbolClass.Index:
            case NjordSymbolClass.Fx:
                return await MassiveListedReference.DescribeAsync(calls, symbol, cancellationToken).ConfigureAwait(false);
            case NjordSymbolClass.Future:
                return await MassiveFutureReference.DescribeAsync(calls, symbol, cancellationToken).ConfigureAwait(false);
            case NjordSymbolClass.Option:
                return await MassiveOptionReference.DescribeAsync(calls, symbol, day, cancellationToken).ConfigureAwait(false);
            default:
                return ReferenceLookup.Failed(ReferenceFailureReason.NotCovered, $"Massive does not describe {symbol}.");
        }
    }

    /// <inheritdoc />
    public async Task<ReferenceLookup> DescribeChainAsync(NjordChain chain, DateOnly day, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chain);
        var apiKey = await _connection.FindApiKeyAsync(cancellationToken).ConfigureAwait(false);
        if (apiKey is null)
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.Unauthorized, _connection.MissingKeyMessage);
        }

        var calls = new MassiveReferenceCalls(_connection, apiKey);
        if (chain.Class == NjordSymbolClass.Future)
        {
            return await MassiveFutureReference.DescribeChainAsync(calls, chain, day, cancellationToken).ConfigureAwait(false);
        }

        return await MassiveOptionReference.DescribeChainAsync(calls, chain, day, cancellationToken).ConfigureAwait(false);
    }
}
