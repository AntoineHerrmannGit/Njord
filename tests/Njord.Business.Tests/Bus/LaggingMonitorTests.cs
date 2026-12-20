using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Delivery;
using Njord.Bus.InMemory;
using Njord.Bus.Topics;
using Njord.Contracts.MarketData;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// A risk monitor follows every quote, but stalls for a moment while it recomputes its limits, just as the opening
/// burst arrives. Its process must not fill its memory with quotes it cannot keep up with, nor slow the strategies
/// that follow the same quotes: beyond what its queue holds, the quotes are set aside, and once it has caught up the
/// monitor is told, instrument by instrument, which quotes it missed, so that it asks for a fresh snapshot.
/// </summary>
public sealed class LaggingMonitorTests : IAsyncLifetime
{
    private const int Instruments = 5;
    private const int QuotesPerInstrument = 100;
    private const int MonitorQueue = 50;
    private static readonly Timestamp _opening = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    private readonly ReplayClock _clock = new(_opening);
    private BusClient _marketData = null!;
    private BusClient _monitor = null!;
    private BusClient _strategy = null!;

    public async ValueTask InitializeAsync()
    {
        var router = new InMemoryBusHub(_clock);
        var cancellation = TestContext.Current.CancellationToken;
        _marketData = await BusClient.ConnectAsync(router, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, cancellation);
        _monitor = await BusClient.ConnectAsync(router, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, cancellation);
        _strategy = await BusClient.ConnectAsync(router, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, cancellation);
    }

    public async ValueTask DisposeAsync()
    {
        await _strategy.DisposeAsync();
        await _monitor.DisposeAsync();
        await _marketData.DisposeAsync();
    }

    [Fact]
    public async Task Monitor_stalled_during_the_opening_burst_is_told_which_quotes_it_missed()
    {
        // Given a strategy following every quote, and a monitor that keeps 50 quotes waiting at most, stalled on the
        // first quote of the day
        var strategyQuotes = 0;
        var strategyHasAll = new TaskCompletionSource();
        _strategy.Subscribe<QuoteUpdate>(new TopicPattern("md.quote.*"), DeliveryMode.EveryMessage, (_, _, _) =>
        {
            if (Interlocked.Increment(ref strategyQuotes) == Instruments * QuotesPerInstrument)
            {
                strategyHasAll.SetResult();
            }

            return ValueTask.CompletedTask;
        });
        var stalled = new TaskCompletionSource();
        var resume = new TaskCompletionSource();
        var monitorQuotes = 0;
        var missed = new ConcurrentDictionary<BusTopic, (long First, long Last)>();
        var caughtUp = new TaskCompletionSource();
        var options = new SubscriptionOptions
        {
            MaximumQueuedMessages = MonitorQueue,
            OnGap = (gap, _) =>
            {
                missed[gap.Topic] = (gap.FirstMissing, gap.LastMissing);
                if (missed.Count == Instruments)
                {
                    caughtUp.TrySetResult();
                }

                return ValueTask.CompletedTask;
            },
        };
        _monitor.Subscribe<QuoteUpdate>(new TopicPattern("md.quote.*"), options, async (_, _, _) =>
        {
            if (Interlocked.Increment(ref monitorQuotes) == 1)
            {
                stalled.SetResult();
                await resume.Task;
            }
        });
        await PublishAsync(instrument: 0, sequence: 1);
        await stalled.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        // When the opening burst arrives, 100 quotes on each of 5 instruments, then the monitor resumes
        for (var sequence = 1; sequence <= QuotesPerInstrument; sequence++)
        {
            for (var instrument = 0; instrument < Instruments; instrument++)
            {
                if (instrument > 0 || sequence > 1)
                {
                    await PublishAsync(instrument, sequence);
                }
            }
        }

        await strategyHasAll.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        resume.SetResult();
        await caughtUp.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        // Then the strategy got every quote; the monitor handled the 51 it kept, and is told of the rest, up to the
        // last quote of each instrument
        Assert.Equal(Instruments * QuotesPerInstrument, strategyQuotes);
        Assert.Equal(1 + MonitorQueue, monitorQuotes);
        Assert.All(missed.Values, range => Assert.Equal(QuotesPerInstrument, range.Last));
        var quotesMissed = missed.Values.Sum(range => range.Last - range.First + 1);
        Assert.Equal(Instruments * QuotesPerInstrument, monitorQuotes + quotesMissed);
    }

    private async Task PublishAsync(int instrument, int sequence)
    {
        var bid = Price.FromDecimal(100m + instrument + (sequence * 0.01m));
        var quote = new QuoteUpdate(new InstrumentId(instrument), _opening, bid, Quantity.FromDecimal(10m), bid, Quantity.FromDecimal(10m));
        await _marketData.PublishAsync(new BusTopic($"md.quote.{instrument}"), quote, CancellationToken.None);
    }
}
