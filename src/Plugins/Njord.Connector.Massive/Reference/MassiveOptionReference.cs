using System.Globalization;
using Njord.Domain.Instruments;
using Njord.Reference;

namespace Njord.Connector.Massive.Reference;

/// <summary>
/// Describes options, one by its symbol (<c>OPT:SPXW.2026-12-18.C.6000</c> ↔ <c>O:SPXW261218C06000000</c>) or every option
/// of a root listed on the day (<c>OPT:SPXW</c>, <c>OPT:AAPL.US</c>). Their identifiers carry the expiry, so they are
/// never reused and apply as far back as the reference goes.
/// </summary>
internal static class MassiveOptionReference
{
    private const int PageSize = 1_000;

    public static async Task<ReferenceLookup> DescribeAsync(MassiveReferenceCalls calls, NjordSymbol symbol, DateOnly day, CancellationToken cancellationToken)
    {
        var code = OptionCode.Of(symbol);
        var massiveRoot = MassiveSymbols.OptionRoot(code.Root);
        if (massiveRoot is null)
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.NotCovered, $"Massive lists the options of the United States only, not {symbol}.");
        }

        var ticker = MassiveSymbols.OptionTicker(massiveRoot, code.Expiry, code.IsCall, code.Strike);
        var asOf = code.Expiry < day ? code.Expiry : day;
        var address = $"v3/reference/options/contracts/{Uri.EscapeDataString(ticker)}?as_of={MassiveReferenceJson.DayText(asOf)}";
        var answer = await calls.GetAsync(address, document => MassiveOptionContract.Read(MassiveReferenceJson.Result(document)), cancellationToken).ConfigureAwait(false);
        if (answer.Failure is not null)
        {
            return MassiveReferenceCalls.Failed(answer.Failure);
        }

        var contract = answer.Value!;
        if (SymbolOf(contract) != symbol)
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.NotFound, $"Massive describes {ticker} as another option than {symbol}.");
        }

        return ReferenceLookup.Found([Describe(calls, contract, symbol)], []);
    }

    public static async Task<ReferenceLookup> DescribeChainAsync(MassiveReferenceCalls calls, NjordChain chain, DateOnly day, CancellationToken cancellationToken)
    {
        var massiveRoot = MassiveSymbols.OptionRoot(chain.Root);
        if (massiveRoot is null)
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.NotCovered, $"Massive lists the options of the United States only, not {chain}.");
        }

        var isIndexRoot = !chain.Root.Contains('.', StringComparison.Ordinal);
        var underlying = isIndexRoot ? calls.IndexOfOptionRoot(massiveRoot) : massiveRoot.TrimEnd("0123456789".ToCharArray());
        var address = $"v3/reference/options/contracts?underlying_ticker={Uri.EscapeDataString(underlying)}&as_of={MassiveReferenceJson.DayText(day)}&limit={PageSize}";
        var answer = await calls.GetAllPagesAsync(address, MassiveOptionContract.Read, cancellationToken).ConfigureAwait(false);
        if (answer.Failure is not null)
        {
            return MassiveReferenceCalls.Failed(answer.Failure);
        }

        var skipped = new SkippedItems();
        var descriptions = new List<InstrumentDescription>();
        foreach (var contract in answer.Value!.Where(candidate => MassiveSymbols.RootOfOptionTicker(candidate.Ticker) == massiveRoot && candidate.IsIndexOption == isIndexRoot))
        {
            var symbol = SymbolOf(contract);
            if (symbol is null)
            {
                skipped.Add($"{contract.Ticker}: a '{contract.ContractType}' option Njord cannot name.");
            }
            else
            {
                descriptions.Add(Describe(calls, contract, symbol));
            }
        }

        if (descriptions.Count == 0)
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.NotFound, $"Massive lists no option of the root {massiveRoot} on {underlying} on {MassiveReferenceJson.DayText(day)}.");
        }

        return ReferenceLookup.Found(descriptions, skipped.ToWarnings());
    }

    private static NjordSymbol? SymbolOf(MassiveOptionContract contract)
    {
        var root = MassiveSymbols.RootOfOptionTicker(contract.Ticker);
        if (root is null || (contract.ContractType != "call" && contract.ContractType != "put"))
        {
            return null;
        }

        return MassiveSymbols.OptionSymbol(root, contract.IsIndexOption, contract.ExpirationDate, contract.ContractType == "call", contract.StrikePrice);
    }

    private static InstrumentDescription Describe(MassiveReferenceCalls calls, MassiveOptionContract contract, NjordSymbol symbol)
    {
        var root = MassiveSymbols.RootOfOptionTicker(contract.Ticker);
        var strike = contract.StrikePrice.ToString("0.############################", CultureInfo.InvariantCulture);
        var name = $"{root} {contract.ExpirationDate:yyyy-MM-dd} {contract.ContractType} {strike}";
        return new InstrumentDescription(name, [
            DatedIdentifier.Always(symbol.ToIdentifier()),
            DatedIdentifier.Always(new InstrumentIdentifier(IdentifierScheme.ForSource(calls.Source), contract.Ticker))]);
    }
}
