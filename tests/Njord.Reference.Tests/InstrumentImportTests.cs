using Njord.Composition;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using static Njord.Reference.Tests.ReferenceSamples;

namespace Njord.Reference.Tests;

public sealed class InstrumentImportTests : IDisposable
{
    private static readonly DataSource _massive = new("MASSIVE");
    private static readonly DateOnly _today = new(2026, 12, 22);

    private readonly FakeReferenceDataProvider _provider = new(_massive);
    private readonly InstrumentReference _reference = new(new InMemoryReferenceDataStore());
    private readonly InstrumentImport _import;

    public InstrumentImportTests()
    {
        _import = new InstrumentImport(new KeyedServiceFactory<DataSource, IReferenceDataProvider>([_provider]), _reference);
    }

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public void Dispose()
        => _reference.Dispose();

    [Fact]
    public async Task Symbol_is_described_by_the_provider_and_merged()
    {
        _provider.Answer("EQ:AAPL.US", ReferenceLookup.Found([Description("Apple Inc.", "EQ:AAPL.US", AtMassive("AAPL"))], ["a warning"]));

        var report = await _import.ImportAsync("EQ:AAPL.US", _massive, _today, Cancellation);

        Assert.True(report.IsComplete);
        Assert.Equal(ImportOutcome.Imported, report.Instruments[0].Outcome);
        Assert.Equal(["a warning"], report.Warnings);
        Assert.Equal([_massive], _import.Sources);
    }

    [Fact]
    public async Task Family_is_described_as_a_whole()
    {
        _provider.Answer("FUT:ES", ReferenceLookup.Found([
            Description("ES March 2027", "FUT:ES.2027-03", AtMassive("ESH7")),
            Description("ES June 2027", "FUT:ES.2027-06", AtMassive("ESM7"))], []));

        var report = await _import.ImportAsync("FUT:ES", _massive, _today, Cancellation);

        Assert.Equal(2, report.Instruments.Count);
        Assert.Equal(["FUT:ES"], _provider.Asked);
    }

    [Fact]
    public async Task Text_that_names_nothing_is_refused_without_asking()
    {
        var report = await _import.ImportAsync("AAPL", _massive, _today, Cancellation);

        Assert.False(report.IsComplete);
        Assert.Contains("neither a Njord symbol", report.Failure, StringComparison.Ordinal);
        Assert.Empty(_provider.Asked);
    }

    [Fact]
    public async Task Unknown_source_is_said()
    {
        var report = await _import.ImportAsync("EQ:AAPL.US", new DataSource("OTHER"), _today, Cancellation);

        Assert.Contains("OTHER", report.Failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Failure_of_the_provider_changes_nothing()
    {
        _provider.Answer("EQ:AAPL.US", ReferenceLookup.Failed(ReferenceFailureReason.Unauthorized, "No API key."));

        var report = await _import.ImportAsync("EQ:AAPL.US", _massive, _today, Cancellation);

        Assert.Equal("No API key.", report.Failure);
        Assert.Null(await _reference.ResolveAsync(NjordSymbol.Parse("EQ:AAPL.US"), _today, Cancellation));
    }

    [Fact]
    public async Task Refused_instrument_makes_the_report_incomplete()
    {
        _provider.Answer("EQ:AAPL.US", ReferenceLookup.Found([new InstrumentDescription("No symbol", [DatedIdentifier.Always(AtMassive("AAPL"))])], []));

        var report = await _import.ImportAsync("EQ:AAPL.US", _massive, _today, Cancellation);

        Assert.Null(report.Failure);
        Assert.False(report.IsComplete);
    }
}
