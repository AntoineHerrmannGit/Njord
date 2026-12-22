using Njord.Composition;
using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference.CorporateActions;

namespace Njord.Reference.Tests.CorporateActions;

/// <summary>A provider that lists the actions it was given, or fails, and counts its calls.</summary>
internal sealed class FakeCorporateActionProvider : ICorporateActionProvider
{
    public DataSource Source { get; } = new("MASSIVE");

    DataSource IKeyedService<DataSource>.Key
        => Source;

    public int Calls { get; private set; }

    public List<CorporateAction> Actions { get; } = [];

    public ReferenceFailure? Failure { get; set; }

    public Task<CorporateActionLookup> FetchAsync(InstrumentEntry instrument, Timestamp recordedAt, CancellationToken cancellationToken)
    {
        Calls++;
        if (Failure is not null)
        {
            return Task.FromResult(CorporateActionLookup.Failed(Failure));
        }

        var recorded = Actions.Select(action => action with { RecordedAt = recordedAt }).ToList();
        return Task.FromResult(CorporateActionLookup.Found(recorded, []));
    }
}
