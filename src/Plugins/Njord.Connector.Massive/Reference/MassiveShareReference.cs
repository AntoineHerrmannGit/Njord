using Njord.Domain.Instruments;
using Njord.Reference;

namespace Njord.Connector.Massive.Reference;

/// <summary>
/// Describes a share or a fund of the United States, with its ticker history: <c>EQ:META.US</c> was <c>EQ:FB.US</c>
/// until 2022-06-09, at Massive as in Njord. The history comes from an endpoint Massive calls experimental: when it
/// fails, or contradicts the current ticker (it gives <c>BRK</c> for <c>BRK.B</c>), the current ticker alone is imported
/// from the listing day, and a warning says so.
/// </summary>
internal static class MassiveShareReference
{
    private static readonly HashSet<string> _fundTypes = new(StringComparer.Ordinal) { "ETF", "ETN", "ETV", "ETS" };

    public static async Task<ReferenceLookup> DescribeAsync(MassiveReferenceCalls calls, NjordSymbol symbol, DateOnly day, CancellationToken cancellationToken)
    {
        var listing = symbol.Text[(symbol.Text.IndexOf(':', StringComparison.Ordinal) + 1)..];
        var ticker = MassiveSymbols.ShareTicker(listing);
        if (ticker is null)
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.NotCovered, $"Massive lists the shares and funds of the United States only, not {symbol}.");
        }

        var address = $"v3/reference/tickers/{Uri.EscapeDataString(ticker)}?date={MassiveReferenceJson.DayText(day)}";
        var answer = await calls.GetAsync(address, document => MassiveTickerDetails.Read(MassiveReferenceJson.Result(document)), cancellationToken).ConfigureAwait(false);
        if (answer.Failure is not null)
        {
            return MassiveReferenceCalls.Failed(answer.Failure);
        }

        var details = answer.Value!;
        if (details.Market != "stocks")
        {
            return ReferenceLookup.Failed(ReferenceFailureReason.NotFound, $"{ticker} is not a share or a fund at Massive, but of the market '{details.Market}'.");
        }

        var actualClass = details.Type is not null && _fundTypes.Contains(details.Type) ? NjordSymbolClass.Etf : NjordSymbolClass.Equity;
        if (actualClass != symbol.Class)
        {
            var kind = actualClass == NjordSymbolClass.Etf ? "a fund" : "a share";
            return ReferenceLookup.Failed(ReferenceFailureReason.NotFound, $"{ticker} is {kind} at Massive: its symbol is {MassiveSymbols.ShareSymbol(ticker, actualClass)}.");
        }

        var warnings = new List<string>();
        var runs = await TickerRunsAsync(calls, details, actualClass, day, warnings, cancellationToken).ConfigureAwait(false);
        var identifiers = new List<DatedIdentifier>();
        foreach (var run in runs)
        {
            var runSymbol = MassiveSymbols.ShareSymbol(run.Ticker, actualClass)!;
            identifiers.Add(new DatedIdentifier(runSymbol.ToIdentifier(), run.From, run.Until));
            identifiers.Add(new DatedIdentifier(new InstrumentIdentifier(IdentifierScheme.ForSource(calls.Source), run.Ticker), run.From, run.Until));
        }

        if (details.CompositeFigi is not null)
        {
            if (InstrumentIdentifier.TryCreate(IdentifierScheme.Figi, details.CompositeFigi, null, out var figi))
            {
                identifiers.Add(DatedIdentifier.Since(figi, runs[0].From));
            }
            else
            {
                warnings.Add($"{ticker}: the FIGI '{details.CompositeFigi}' of Massive is not valid; it is left out.");
            }
        }

        return ReferenceLookup.Found([new InstrumentDescription(details.Name, identifiers)], warnings);
    }

    /// <summary>The tickers of the company over time, oldest first; the ticker of <paramref name="day"/> alone when the history cannot be used.</summary>
    private static async Task<IReadOnlyList<TickerRun>> TickerRunsAsync(
        MassiveReferenceCalls calls, MassiveTickerDetails details, NjordSymbolClass symbolClass, DateOnly day, List<string> warnings, CancellationToken cancellationToken)
    {
        var current = new List<TickerRun> { new(details.Ticker, details.ListDate ?? DatedIdentifier.EarliestDay, null) };
        var id = Uri.EscapeDataString(details.CompositeFigi ?? details.Ticker);
        var answer = await calls.GetAsync($"vX/reference/tickers/{id}/events?types=ticker_change", MassiveTickerChange.ReadAll, cancellationToken).ConfigureAwait(false);
        if (answer.Failure is not null)
        {
            warnings.Add($"{details.Ticker}: no ticker history from Massive ({answer.Failure.Message}); the current ticker is imported from its listing day.");
            return current;
        }

        var changes = answer.Value!;
        if (changes.Count == 0)
        {
            return current;
        }

        var unwritable = changes.FirstOrDefault(change => MassiveSymbols.ShareSymbol(change.Ticker, symbolClass) is null);
        if (unwritable is not null)
        {
            warnings.Add($"{details.Ticker}: the former ticker '{unwritable.Ticker}' cannot be written as a Njord symbol; the current ticker is imported from its listing day.");
            return current;
        }

        var runs = new List<TickerRun>();
        for (var position = 0; position < changes.Count; position++)
        {
            DateOnly? until = position + 1 < changes.Count ? changes[position + 1].Day : null;
            runs.Add(new TickerRun(changes[position].Ticker, changes[position].Day, until));
        }

        var runOfDay = runs.LastOrDefault(run => run.From <= day) ?? runs[0];
        if (runOfDay.Ticker != details.Ticker)
        {
            warnings.Add($"{details.Ticker}: the ticker history of Massive says '{runOfDay.Ticker}' instead; the current ticker is imported from its listing day.");
            return current;
        }

        return runs;
    }
}
