using Njord.Connector.Massive.Datasets;
using Njord.Domain.Instruments;
using Njord.Reference;

namespace Njord.Connector.Massive.Reference;

/// <summary>
/// Describes futures, one by its symbol (<c>FUT:ES.2026-12</c> ↔ <c>ESZ6</c>) or every contract of a product listed on
/// the day (<c>FUT:ES</c>). Massive keeps a line per contract and per day: only the latest is read. A ticker of Massive
/// comes back every ten years, so it applies from the first to the last trading day; the Njord symbol, which carries
/// the year, never ends.
/// </summary>
internal static class MassiveFutureReference
{
    private const int PageSize = 1_000;
    private const int MonthsBeforeLastTrade = 3;

    /// <summary>Massive has no line on some days, such as Saturdays: the family is looked for over a few days.</summary>
    private const int DaysToFindListing = 4;

    public static async Task<ReferenceLookup> DescribeAsync(MassiveReferenceCalls calls, NjordSymbol symbol, CancellationToken cancellationToken)
    {
        var code = FutureCode.Of(symbol);
        var ticker = MassiveSymbols.FutureTicker(code.Product, code.Year, code.Month);
        var month = new DateOnly(code.Year, code.Month, 1);
        var address = $"futures/v1/contracts?ticker={Uri.EscapeDataString(ticker)}"
            + $"&last_trade_date.gte={MassiveReferenceJson.DayText(month.AddMonths(-MonthsBeforeLastTrade))}"
            + $"&last_trade_date.lte={MassiveReferenceJson.DayText(month.AddMonths(2).AddDays(-1))}"
            + "&sort=date.desc&limit=1";
        var answer = await calls.GetAsync(address, document => MassiveJson.Results(document).Select(MassiveFutureContract.Read).FirstOrDefault(), cancellationToken).ConfigureAwait(false);
        if (answer.Failure is not null)
        {
            return MassiveReferenceCalls.Failed(answer.Failure);
        }

        var contract = answer.Value;
        if (contract is null || contract.Type == "combo" || SymbolOf(contract) != symbol)
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.NotFound, $"Massive knows no future {ticker} for {symbol}.");
        }

        return ReferenceLookup.Found([Describe(calls, contract, symbol)], []);
    }

    public static async Task<ReferenceLookup> DescribeChainAsync(MassiveReferenceCalls calls, NjordChain chain, DateOnly day, CancellationToken cancellationToken)
    {
        var address = $"futures/v1/contracts?product_code={Uri.EscapeDataString(chain.Root)}&type=single"
            + $"&date.gte={MassiveReferenceJson.DayText(day.AddDays(-DaysToFindListing))}&date.lte={MassiveReferenceJson.DayText(day)}"
            + $"&sort=date.desc&limit={PageSize}";
        var answer = await calls.GetAllPagesAsync(address, MassiveFutureContract.Read, cancellationToken).ConfigureAwait(false);
        if (answer.Failure is not null)
        {
            return MassiveReferenceCalls.Failed(answer.Failure);
        }

        var skipped = new SkippedItems();
        var descriptions = new List<InstrumentDescription>();
        var seen = new HashSet<NjordSymbol>();
        foreach (var contract in answer.Value!.Where(candidate => candidate.ProductCode == chain.Root))
        {
            var symbol = SymbolOf(contract);
            if (symbol is null)
            {
                skipped.Add($"{contract.Ticker}: Njord cannot read its contract month.");
            }
            else if (seen.Add(symbol))
            {
                descriptions.Add(Describe(calls, contract, symbol));
            }
        }

        if (descriptions.Count == 0)
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.NotFound, $"Massive lists no future of the product {chain.Root} on {MassiveReferenceJson.DayText(day)}.");
        }

        return ReferenceLookup.Found(descriptions, skipped.ToWarnings());
    }

    private static NjordSymbol? SymbolOf(MassiveFutureContract contract)
        => MassiveSymbols.FutureSymbol(contract.ProductCode, contract.Ticker, contract.LastTradeDate);

    private static InstrumentDescription Describe(MassiveReferenceCalls calls, MassiveFutureContract contract, NjordSymbol symbol)
    {
        var first = contract.FirstTradeDate ?? DatedIdentifier.EarliestDay;
        var code = new InstrumentIdentifier(IdentifierScheme.ForSource(calls.Source), contract.Ticker);
        return new InstrumentDescription(contract.Name, [
            DatedIdentifier.Since(symbol.ToIdentifier(), first),
            new DatedIdentifier(code, first, contract.LastTradeDate.AddDays(1))]);
    }
}
