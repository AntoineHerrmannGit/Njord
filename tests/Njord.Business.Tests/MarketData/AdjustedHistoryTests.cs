using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Delivery;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Contracts.History;
using Njord.Contracts.Reference;
using Njord.Data;
using Njord.Data.Adjustment;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Host;
using Njord.Reference;
using Njord.Storage;

namespace Njord.Business.Tests.MarketData;

/// <summary>
/// Apple splits 4:1 on Wednesday and detaches a dividend on Friday. The splits and dividends come with the history, or
/// on the command of the user; the researcher then reads the week as traded, or adjusted, from the data folder.
/// </summary>
public sealed class AdjustedHistoryTests : IAsyncDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly SeriesKey _appleMinutes = new(new InstrumentId(1842), MarketDataType.Bars(BarPeriod.OneMinute), new DataSource("MASSIVE"));
    private static readonly DateOnly _monday = new(2026, 12, 14);
    private static readonly DateOnly _wednesday = new(2026, 12, 16);
    private static readonly DateOnly _friday = new(2026, 12, 18);

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-adjusted-").FullName;
    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private readonly ReplayClock _clock = new(DayRange.StartOf(_friday.AddDays(1)) + TimeSpanNs.FromSeconds(9 * 3_600));
    private readonly MassiveStub _massive = new();
    private readonly HttpClient _http;
    private IHost _host = null!;
    private BusClient _researcher = null!;

    public AdjustedHistoryTests()
    {
        _http = new HttpClient(_massive);
    }

    public async ValueTask DisposeAsync()
    {
        await _researcher.DisposeAsync();
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
        _http.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Week_loaded_brings_its_split_and_dividend_and_is_read_raw_or_adjusted()
    {
        // Given a week at 400, a split on Wednesday to 100, and a dividend of 1 on Friday
        await StartAsync();
        PublishWeek();

        // When the researcher loads the week
        var updated = await LoadWeekAsync();

        // Then the missing split and dividend were added on the way, and each reading tells its own story
        Assert.Equal(CorporateActionUpdateOutcome.Succeeded, updated.Outcome);
        Assert.Equal(2, updated.AddedCount);
        Assert.Equal([400m, 400m, 100m, 100m, 99m], (await ReadWeekAsync(PriceAdjustment.Raw)).Select(bar => bar.Close.ToDecimal()));
        Assert.Equal([99m, 99m, 99m, 99m, 99m], (await ReadWeekAsync(PriceAdjustment.TotalReturn)).Select(bar => bar.Close.ToDecimal()));
        var capital = await ReadWeekAsync(PriceAdjustment.Capital);
        Assert.Equal([100m, 100m, 100m, 100m, 99m], capital.Select(bar => bar.Close.ToDecimal()));
        Assert.Equal([400m, 400m, 100m, 100m, 100m], capital.Select(bar => bar.Volume.ToDecimal()));
    }

    [Fact]
    public async Task Second_load_of_the_day_does_not_ask_again_but_the_user_can()
    {
        // Given a week loaded, then a dividend published by Massive
        await StartAsync();
        PublishWeek();
        await LoadWeekAsync();
        _massive.PublishDividend(_monday.AddDays(1), 2m);

        // When the week is loaded again, then the user sends the command
        var loaded = await LoadWeekAsync();
        var callsBefore = _massive.CorporateActionCalls;
        var asked = await UpdateAsync();

        // Then only the command asked Massive, and it added what was missing
        Assert.Equal(CorporateActionUpdateOutcome.UpToDate, loaded.Outcome);
        Assert.Equal(2, callsBefore);
        Assert.Equal(CorporateActionUpdateOutcome.Succeeded, asked.Outcome);
        Assert.Equal(1, asked.AddedCount);
        Assert.Equal(4, _massive.CorporateActionCalls);
    }

    [Fact]
    public async Task Splits_out_of_order_at_the_provider_do_not_prevent_the_load()
    {
        // Given Massive serving the bars but not the splits
        await StartAsync();
        PublishWeek();
        _massive.CorporateActionsAreDown = true;

        // When the week is loaded
        var updated = await LoadWeekAsync();

        // Then the user is told, the history is there, and its adjusted reading says the actions were never checked
        Assert.Equal(CorporateActionUpdateOutcome.ProviderFailed, updated.Outcome);
        Assert.NotNull(updated.Reason);
        Assert.Equal(5, (await ReadWeekAsync(PriceAdjustment.Raw)).Count);
        Assert.Equal(400m, (await ReadWeekAsync(PriceAdjustment.Capital, wereChecked: false))[0].Close.ToDecimal());
    }

    private void PublishWeek()
    {
        decimal[] closes = [400m, 400m, 100m, 100m, 99m];
        for (var index = 0; index < closes.Length; index++)
        {
            var open = DayRange.StartOf(_monday.AddDays(index)) + TimeSpanNs.FromSeconds((14 * 3_600) + (30 * 60));
            _massive.PublishBar(open.Nanoseconds / 1_000_000, closes[index]);
        }

        _massive.PublishSplit(_wednesday, 4);
        _massive.PublishDividend(_friday, 1m);
    }

    private async Task StartAsync()
    {
        await File.WriteAllTextAsync(Path.Combine(_folder, "secrets.json"), """{ "massive.api_key": "free-plan-key" }""", TestContext.Current.CancellationToken);
        await ReferenceSamples.WriteAppleAsync(Path.Combine(_folder, "data"), TestContext.Current.CancellationToken);
        var builder = HostComposition.CreateBuilder([], [
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>("Njord:Data:Folder", Path.Combine(_folder, "data")),
            new KeyValuePair<string, string?>("Njord:Data:SecretsFile", Path.Combine(_folder, "secrets.json")),
            new KeyValuePair<string, string?>("Njord:Plugins:massive:CallsPerMinute", "100")]);
        builder.Services.AddSingleton<IClock>(_clock);
        builder.Services.AddSingleton(_http);
        _host = builder.Build();
        await _host.StartAsync(TestContext.Current.CancellationToken);
        var connector = new SocketBusConnector(_socketPath, HostComposition.Catalogs, SocketBusSettings.Default, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        _researcher = await BusClient.ConnectAsync(connector, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
    }

    /// <summary>Loads the week and returns how its update of corporate actions ended.</summary>
    private async Task<CorporateActionsUpdated> LoadWeekAsync()
    {
        var loadId = Guid.NewGuid();
        var finished = new TaskCompletionSource<HistoryLoadFinished>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var subscription = _researcher.Subscribe<HistoryLoadFinished>(new TopicPattern(HistoryTopics.EventsOf(loadId)), DeliveryMode.EveryMessage, (end, _, _) =>
        {
            finished.TrySetResult(end);
            return ValueTask.CompletedTask;
        });
        var command = new LoadHistory(loadId, "EQ:AAPL.US", null, "bars-1m", "MASSIVE", _monday, _friday);
        var updated = await SendAndAwaitUpdateAsync(loadId, new BusTopic(HistoryTopics.Load), command);
        var end = await finished.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        Assert.Equal(HistoryLoadOutcome.Succeeded, end.Outcome);
        return updated;
    }

    private Task<CorporateActionsUpdated> UpdateAsync()
    {
        var updateId = Guid.NewGuid();
        var command = new UpdateCorporateActions(updateId, "EQ:AAPL.US", null, null, false);
        return SendAndAwaitUpdateAsync(updateId, new BusTopic(ReferenceTopics.UpdateCorporateActions), command);
    }

    private async Task<CorporateActionsUpdated> SendAndAwaitUpdateAsync<TCommand>(Guid id, BusTopic topic, TCommand command)
        where TCommand : Njord.Serialization.IBusMessage<TCommand>
    {
        var updated = new TaskCompletionSource<CorporateActionsUpdated>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var subscription = _researcher.Subscribe<CorporateActionsUpdated>(new TopicPattern(ReferenceTopics.CorporateActionsUpdated(id)), DeliveryMode.EveryMessage, (end, _, _) =>
        {
            updated.TrySetResult(end);
            return ValueTask.CompletedTask;
        });
        await _researcher.FlushAsync(TestContext.Current.CancellationToken);
        var sent = await _researcher.SendAsync(topic, command, _patience, TestContext.Current.CancellationToken);
        Assert.True(sent.Reply!.IsAccepted, sent.Reply.Reason);
        return await updated.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
    }

    /// <summary>Reads the week as another process does: from the data folder, without the Host.</summary>
    private async Task<List<Bar>> ReadWeekAsync(PriceAdjustment adjustment, bool wereChecked = true)
    {
        var data = new ConfigurationBuilder()
            .AddInMemoryCollection([
                new KeyValuePair<string, string?>("Folder", Path.Combine(_folder, "data")),
                new KeyValuePair<string, string?>("MarketTimeZones:US", "America/New_York")])
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IClock>(_clock);
        services.AddParquetMarketDataStore(data).AddJsonReferenceDataStore(data).AddInstrumentReference().AddMarketDataHistory(data);
        await using var process = services.BuildServiceProvider();
        var result = await process.GetRequiredService<AdjustedHistoryReader>().GetAsync<Bar>(
            _appleMinutes, DayRange.StartOf(_monday), DayRange.StartOf(_friday.AddDays(1)), adjustment, null, TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);
        Assert.Empty(result.SkippedActions);
        if (adjustment != PriceAdjustment.Raw)
        {
            Assert.Equal(wereChecked, result.ActionsCheckedAt is not null);
        }

        var bars = new List<Bar>();
        await foreach (var day in result.Days.WithCancellation(TestContext.Current.CancellationToken))
        {
            bars.AddRange(day.Events.ToArray());
        }

        return bars;
    }
}
