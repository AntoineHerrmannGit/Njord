using Njord.Composition;
using Njord.Connector.Massive.Reference;
using Njord.Data.Sources;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;
using Njord.Reference.CorporateActions;

namespace Njord.Connector.Massive;

/// <summary>
/// The splits, stock dividends and cash dividends of the shares and funds of the United States (DATA-10), from
/// <c>stocks/v1/splits</c> and <c>stocks/v1/dividends</c>, asked under each ticker the instrument had, for the days it
/// had it: another company may have used the same ticker before or after. Massive lists neither spin-offs nor rights
/// issues. How far back it goes depends on the plan.
/// </summary>
public sealed class MassiveCorporateActionProvider : ICorporateActionProvider
{
    private const int PageSize = 5_000;

    private readonly MassiveConnection _connection;

    /// <summary>Creates the provider over the access to Massive shared by the plugin.</summary>
    public MassiveCorporateActionProvider(MassiveConnection connection)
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
    public async Task<CorporateActionLookup> FetchAsync(InstrumentEntry instrument, Timestamp recordedAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        var apiKey = await _connection.FindApiKeyAsync(cancellationToken).ConfigureAwait(false);
        if (apiKey is null)
        {
            return CorporateActionLookup.Failed(new ReferenceFailure(ReferenceFailureReason.Unauthorized, _connection.MissingKeyMessage));
        }

        var calls = new MassiveReferenceCalls(_connection, apiKey);
        var splits = new List<MassiveSplit>();
        var dividends = new List<MassiveDividend>();
        var scheme = IdentifierScheme.ForSource(Source);
        foreach (var ticker in instrument.Identifiers.Where(mapping => mapping.Identifier.Scheme == scheme).OrderBy(mapping => mapping.Validity.From))
        {
            var splitAnswer = await calls.GetAllPagesAsync(Address("splits", "execution_date", ticker), MassiveSplit.Read, cancellationToken).ConfigureAwait(false);
            if (splitAnswer.Failure is not null)
            {
                return Failed(splitAnswer.Failure);
            }

            var dividendAnswer = await calls.GetAllPagesAsync(Address("dividends", "ex_dividend_date", ticker), MassiveDividend.Read, cancellationToken).ConfigureAwait(false);
            if (dividendAnswer.Failure is not null)
            {
                return Failed(dividendAnswer.Failure);
            }

            splits.AddRange(splitAnswer.Value!);
            dividends.AddRange(dividendAnswer.Value!);
        }

        var reader = new MassiveCorporateActionReader(instrument.Id, recordedAt);
        var actions = new List<CorporateAction>();
        actions.AddRange(reader.ReadSplits(splits));
        actions.AddRange(reader.ReadDividends(dividends));
        return CorporateActionLookup.Found(actions, reader.Warnings);
    }

    private static string Address(string endpoint, string dateField, IdentifierMapping ticker)
    {
        var from = MassiveReferenceJson.DayText(DayRange.DayOf(ticker.Validity.From));
        var address = $"stocks/v1/{endpoint}?ticker={Uri.EscapeDataString(ticker.Identifier.Value)}&{dateField}.gte={from}";
        if (ticker.Validity.Until is not null)
        {
            address += $"&{dateField}.lt={MassiveReferenceJson.DayText(DayRange.DayOf(ticker.Validity.Until.Value))}";
        }

        return $"{address}&limit={PageSize}";
    }

    private static CorporateActionLookup Failed(ProviderFailure failure)
        => CorporateActionLookup.Failed(MassiveReferenceCalls.Failed(failure).Failure!);
}
