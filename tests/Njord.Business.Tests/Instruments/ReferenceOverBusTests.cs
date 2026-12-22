using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Delivery;
using Njord.Bus.Protocol;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Contracts.Reference;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Host;

namespace Njord.Business.Tests.Instruments;

/// <summary>
/// A screen of another process works with the instrument reference over the bus: it imports instruments, finds them by
/// any code, and learns what a symbol designates. The Host alone calls Massive and writes the reference.
/// </summary>
public sealed class ReferenceOverBusTests : IAsyncDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly DateOnly _today = new(2026, 12, 22);

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-reference-").FullName;
    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private readonly ReplayClock _clock = new(DayRange.StartOf(_today) + TimeSpanNs.FromSeconds(9 * 3_600));
    private readonly MassiveReferenceStub _massive = new();
    private readonly HttpClient _http;
    private IHost _host = null!;
    private BusClient _screen = null!;

    public ReferenceOverBusTests()
    {
        _http = new HttpClient(_massive);
    }

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await _screen.DisposeAsync();
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
        _http.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Index_imported_from_a_screen_is_then_found_by_its_code_and_resolved()
    {
        // Given the S&P 500 at Massive, not yet in the reference
        await StartAsync();
        _massive.Publish("v3/reference/tickers?ticker=I%3ASPX&market=indices", """{"status":"OK","results":[{"ticker":"I:SPX","name":"S&P 500","market":"indices"}]}""");
        var before = await ResolveAsync("IDX:SPX");

        // When the screen imports it
        var (acknowledgement, finished) = await ImportAsync("IDX:SPX");

        // Then it is told imported, and the screen finds it by its code at Massive under its Njord symbol
        Assert.Contains("import it first", before.Reason, StringComparison.Ordinal);
        Assert.True(acknowledgement.IsAccepted);
        Assert.Equal(InstrumentImportOutcome.Succeeded, finished!.Outcome);
        Assert.Equal(1, finished.ImportedCount);
        var found = await SearchAsync("i:spx", 20);
        Assert.Equal("IDX:SPX", Assert.Single(found.Instruments).Symbol);
        var resolved = await ResolveAsync("IDX:SPX");
        Assert.Equal(found.Instruments[0], resolved.Instrument);
    }

    [Fact]
    public async Task Search_returns_the_number_asked_and_tells_how_many_there_are()
    {
        // Given two futures imported as a family
        await StartAsync();
        _massive.Publish("futures/v1/contracts?product_code=ES&type=single&date.gte=2026-12-18&date.lte=2026-12-22&sort=date.desc&limit=1000", """
            {"status":"OK","results":[
             {"ticker":"ESH7","product_code":"ES","name":"ESH7 Future","type":"single","first_trade_date":"2022-03-18","last_trade_date":"2027-03-19"},
             {"ticker":"ESM7","product_code":"ES","name":"ESM7 Future","type":"single","first_trade_date":"2022-06-17","last_trade_date":"2027-06-18"}]}
            """);
        await ImportAsync("FUT:ES");

        // When the screen searches by name, for one instrument at most
        var found = await SearchAsync("future", 1);

        // Then
        Assert.Equal("FUT:ES.2027-03", Assert.Single(found.Instruments).Symbol);
        Assert.Equal(2, found.TotalCount);
    }

    [Fact]
    public async Task Import_the_provider_cannot_serve_ends_with_its_reason()
    {
        // Given Massive without this index
        await StartAsync();

        // When the screen imports it
        var (acknowledgement, finished) = await ImportAsync("IDX:XYZ");

        // Then
        Assert.True(acknowledgement.IsAccepted);
        Assert.Equal(InstrumentImportOutcome.ProviderFailed, finished!.Outcome);
        Assert.NotNull(finished.Reason);
    }

    [Fact]
    public async Task Text_that_names_nothing_is_rejected_at_once()
    {
        // Given the desk's Host
        await StartAsync();

        // When the screen asks with a bare ticker
        var (acknowledgement, _) = await ImportAsync("AAPL");
        var resolved = await ResolveAsync("AAPL");

        // Then both are refused, saying what a symbol looks like, without calling Massive
        Assert.Contains("EQ:AAPL.US", acknowledgement.Reason, StringComparison.Ordinal);
        Assert.Contains("EQ:AAPL.US", resolved.Reason, StringComparison.Ordinal);
        Assert.Equal(0, _massive.Calls);
    }

    private async Task StartAsync()
    {
        var secrets = Path.Combine(_folder, "secrets.json");
        await File.WriteAllTextAsync(secrets, $$"""{ "massive.api_key": "{{MassiveReferenceStub.ApiKey}}" }""", Cancellation);
        var builder = HostComposition.CreateBuilder([], [
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>("Njord:Data:Folder", Path.Combine(_folder, "data")),
            new KeyValuePair<string, string?>("Njord:Data:SecretsFile", secrets)]);
        builder.Services.AddSingleton<IClock>(_clock);
        builder.Services.AddSingleton(_http);
        _host = builder.Build();
        await _host.StartAsync(Cancellation);
        var connector = new SocketBusConnector(_socketPath, HostComposition.Catalogs, SocketBusSettings.Default, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        _screen = await BusClient.ConnectAsync(connector, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, Cancellation);
    }

    private async Task<(CommandAcknowledgement Acknowledgement, InstrumentImportFinished? Finished)> ImportAsync(string request)
    {
        var importId = Guid.NewGuid();
        var end = new TaskCompletionSource<InstrumentImportFinished>(TaskCreationOptions.RunContinuationsAsynchronously);
        var topic = new TopicPattern(ReferenceTopics.ImportFinished(importId));
        await using var subscription = _screen.Subscribe<InstrumentImportFinished>(topic, DeliveryMode.EveryMessage, (finished, _, _) =>
        {
            end.TrySetResult(finished);
            return ValueTask.CompletedTask;
        });
        await _screen.FlushAsync(Cancellation);
        var sent = await _screen.SendAsync(new BusTopic(ReferenceTopics.Import), new ImportInstruments(importId, request, null), _patience, Cancellation);
        var acknowledgement = sent.Reply!;
        if (!acknowledgement.IsAccepted)
        {
            return (acknowledgement, null);
        }

        return (acknowledgement, await end.Task.WaitAsync(_patience, Cancellation));
    }

    private async Task<ResolvedInstrument> ResolveAsync(string symbol)
    {
        var answer = await _screen.RequestAsync<ResolveInstrument, ResolvedInstrument>(
            new BusTopic(ReferenceTopics.Resolve), new ResolveInstrument(symbol, null), _patience, Cancellation);
        return answer.Reply!;
    }

    private async Task<InstrumentSearchResult> SearchAsync(string text, int maximumCount)
    {
        var answer = await _screen.RequestAsync<SearchInstruments, InstrumentSearchResult>(
            new BusTopic(ReferenceTopics.Search), new SearchInstruments(text, null, maximumCount), _patience, Cancellation);
        return answer.Reply!;
    }
}
