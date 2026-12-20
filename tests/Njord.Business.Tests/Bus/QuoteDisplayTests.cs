using System.Threading.Channels;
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
/// Quotes published by the process that receives market data reach the displays through the bus, with their exact
/// fixed-point prices. A display slower than the market never slows the publisher: it skips to the latest quote of
/// each instrument instead of lagging behind.
/// </summary>
public sealed class QuoteDisplayTests : IAsyncLifetime
{
    private static readonly Timestamp _morning = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 30, 0, DateTimeKind.Utc));
    private static readonly InstrumentId _future = new(1842);
    private static readonly InstrumentId _stock = new(7);

    private readonly ReplayClock _clock = new(_morning);
    private BusClient _marketData = null!;
    private BusClient _display = null!;

    public async ValueTask InitializeAsync()
    {
        var router = new InMemoryBusHub(_clock);
        var cancellation = TestContext.Current.CancellationToken;
        _marketData = await BusClient.ConnectAsync(router, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, cancellation);
        _display = await BusClient.ConnectAsync(router, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, cancellation);
    }

    [Fact]
    public async Task Display_shows_the_exact_quote_published_by_market_data()
    {
        // Given a display that shows every quote
        var shown = Channel.CreateUnbounded<QuoteUpdate>();
        _display.Subscribe<QuoteUpdate>(new TopicPattern("md.quote.*"), DeliveryMode.LatestPerTopic, (quote, _, _) =>
        {
            shown.Writer.TryWrite(quote);
            return ValueTask.CompletedTask;
        });

        // When market data publishes a quote of 5 000.25 / 5 000.50
        var quote = Quote(_future, 5_000.25m, 5_000.5m);
        await _marketData.PublishAsync(QuoteTopic(_future), quote, CancellationToken.None);

        // Then the display shows exactly that quote
        Assert.Equal(quote, await NextAsync(shown));
    }

    [Fact]
    public async Task Slow_display_skips_to_the_latest_quote_of_each_instrument()
    {
        // Given a display still drawing the first quote of the future
        var shown = Channel.CreateUnbounded<QuoteUpdate>();
        var drawing = new TaskCompletionSource();
        var drawn = new TaskCompletionSource();
        _display.Subscribe<QuoteUpdate>(new TopicPattern("md.quote.*"), DeliveryMode.LatestPerTopic, async (quote, _, _) =>
        {
            shown.Writer.TryWrite(quote);
            if (!drawing.Task.IsCompleted)
            {
                drawing.SetResult();
                await drawn.Task;
            }
        });
        await _marketData.PublishAsync(QuoteTopic(_future), Quote(_future, 5_000m, 5_000.25m), CancellationToken.None);
        await drawing.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // When the future ticks three times and the stock once before the display is ready
        await _marketData.PublishAsync(QuoteTopic(_future), Quote(_future, 5_000.25m, 5_000.5m), CancellationToken.None);
        await _marketData.PublishAsync(QuoteTopic(_stock), Quote(_stock, 101m, 101.02m), CancellationToken.None);
        await _marketData.PublishAsync(QuoteTopic(_future), Quote(_future, 5_000.5m, 5_000.75m), CancellationToken.None);
        await _marketData.PublishAsync(QuoteTopic(_future), Quote(_future, 5_000.75m, 5_001m), CancellationToken.None);
        drawn.SetResult();

        // Then the display draws the latest quote of the future, then the stock, and nothing older
        var first = await NextAsync(shown);
        var future = await NextAsync(shown);
        var stock = await NextAsync(shown);
        Assert.Equal(5_000m, first.Bid.ToDecimal());
        Assert.Equal(5_000.75m, future.Bid.ToDecimal());
        Assert.Equal(_stock, stock.Instrument);
        Assert.False(shown.Reader.TryRead(out _));
    }

    public async ValueTask DisposeAsync()
    {
        await _display.DisposeAsync();
        await _marketData.DisposeAsync();
    }

    private static BusTopic QuoteTopic(InstrumentId instrument)
        => new BusTopic("md.quote").Append(instrument.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static QuoteUpdate Quote(InstrumentId instrument, decimal bid, decimal ask)
        => new(instrument, _morning, Price.FromDecimal(bid), Quantity.FromDecimal(10m), Price.FromDecimal(ask), Quantity.FromDecimal(10m));

    private static async Task<QuoteUpdate> NextAsync(Channel<QuoteUpdate> shown)
    {
        using var safety = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        return await shown.Reader.ReadAsync(safety.Token);
    }
}
