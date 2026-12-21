using Njord.Connector.Massive.Datasets;
using Njord.Domain.Instruments;
using Njord.Reference;

namespace Njord.Connector.Massive.Reference;

/// <summary>
/// Describes an index (<c>IDX:SPX</c> ↔ <c>I:SPX</c>) or a currency pair (<c>FX:EURUSD</c> ↔ <c>C:EURUSD</c>). Massive does
/// not tell since when they exist: their identifiers apply as far back as the reference goes.
/// </summary>
internal static class MassiveListedReference
{
    public static async Task<ReferenceLookup> DescribeAsync(MassiveReferenceCalls calls, NjordSymbol symbol, CancellationToken cancellationToken)
    {
        var code = symbol.Text[(symbol.Text.IndexOf(':', StringComparison.Ordinal) + 1)..];
        var isIndex = symbol.Class == NjordSymbolClass.Index;
        var ticker = isIndex ? MassiveSymbols.IndexTicker(code) : MassiveSymbols.CurrencyTicker(code);
        var market = isIndex ? "indices" : "fx";
        var address = $"v3/reference/tickers?ticker={Uri.EscapeDataString(ticker)}&market={market}";
        var answer = await calls.GetAsync(
            address,
            document => MassiveJson.Results(document).Select(MassiveTickerDetails.Read).FirstOrDefault(details => details.Ticker == ticker),
            cancellationToken).ConfigureAwait(false);
        if (answer.Failure is not null)
        {
            return MassiveReferenceCalls.Failed(answer.Failure);
        }

        if (answer.Value is null)
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.NotFound, $"Massive knows no {(isIndex ? "index" : "currency pair")} {ticker}.");
        }

        var identifiers = new List<DatedIdentifier>
        {
            DatedIdentifier.Always(symbol.ToIdentifier()),
            DatedIdentifier.Always(new InstrumentIdentifier(IdentifierScheme.ForSource(calls.Source), ticker)),
        };
        return ReferenceLookup.Found([new InstrumentDescription(answer.Value.Name, identifiers)], []);
    }
}
