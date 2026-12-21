using Njord.Composition;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Reference.Tests;

/// <summary>A provider of reference data that answers what it was told to, and keeps what it was asked.</summary>
internal sealed class FakeReferenceDataProvider : IReferenceDataProvider
{
    private readonly Dictionary<string, ReferenceLookup> _answers = new(StringComparer.Ordinal);

    public FakeReferenceDataProvider(DataSource source)
    {
        Source = source;
    }

    public DataSource Source { get; }

    DataSource IKeyedService<DataSource>.Key
        => Source;

    public List<string> Asked { get; } = [];

    public void Answer(string request, ReferenceLookup lookup)
        => _answers[request] = lookup;

    public Task<ReferenceLookup> DescribeAsync(NjordSymbol symbol, DateOnly day, CancellationToken cancellationToken)
        => Task.FromResult(AnswerTo(symbol.Text));

    public Task<ReferenceLookup> DescribeChainAsync(NjordChain chain, DateOnly day, CancellationToken cancellationToken)
        => Task.FromResult(AnswerTo(chain.Text));

    private ReferenceLookup AnswerTo(string request)
    {
        Asked.Add(request);
        return _answers.GetValueOrDefault(request) ?? ReferenceLookup.Failed(ReferenceFailureReason.NotFound, $"Unknown {request}.");
    }
}
