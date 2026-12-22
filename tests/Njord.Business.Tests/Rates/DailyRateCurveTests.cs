using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Business.Tests.Bus;
using Njord.Data.Rates;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Rates;
using Njord.Domain.Time;
using Njord.Host;

namespace Njord.Business.Tests.Rates;

/// <summary>A curve the researcher loaded once stays up to date while the Host runs, without asking again.</summary>
public sealed class DailyRateCurveTests : IAsyncDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(30);
    private static readonly RateCurveId _euro = new(new Currency("EUR"), "ALL", new DataSource("ECB"));
    private static readonly DateOnly _friday = new(2026, 12, 18);
    private static readonly DateOnly _monday = new(2026, 12, 21);

    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private readonly EcbStub _ecb = new();
    private readonly AwaitableRateCurveStore _store = new();
    private readonly ManualTimeProvider _time = new();
    private IHost? _host;

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.StopAsync(CancellationToken.None);
            _host.Dispose();
        }

        _ecb.Dispose();
        File.Delete(_socketPath);
    }

    [Fact]
    public async Task Curve_loaded_on_friday_gets_the_day_of_monday_when_the_host_starts()
    {
        // Given the euro curve loaded on Friday, and Monday's published since
        LoadedOnFriday();
        _ecb.PublishFlat(_monday, 3.84);

        // When the Host starts on Tuesday
        await StartHostOnTuesdayAsync();

        // Then Monday's curve is recorded
        var history = await NextSaveAsync();
        Assert.Equal(_monday, history.LastDay);
        Assert.Equal(0.0384, history.FindOn(_monday)!.Curve.ZeroRateAt(10), 1e-12);

        // And the curves nobody loaded are not downloaded
        Assert.Contains("G_N_C", Assert.Single(_ecb.Asked), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ecb_out_of_order_is_asked_again_an_hour_later()
    {
        // Given the ECB out of order when the Host starts
        LoadedOnFriday();
        _ecb.IsDown = true;
        await StartHostOnTuesdayAsync();
        Assert.True(await _ecb.Answers.WaitAsync(_patience, Cancellation));

        // When it is back an hour later
        _ecb.PublishFlat(_monday, 3.84);
        _ecb.IsDown = false;
        _time.Advance(TimeSpan.FromHours(1));

        // Then the curve is updated
        Assert.Equal(_monday, (await NextSaveAsync()).LastDay);
    }

    private void LoadedOnFriday()
    {
        var published = new PublishedRateCurve(_friday, new SvenssonCurve(new SvenssonParameters(3.8, 0, 0, 0, 1, 2), 0.25, 30));
        _store.Put(RateCurveHistory.Empty(_euro).With([published], DayRange.StartOf(new DateOnly(2026, 12, 19))));
    }

    private async Task StartHostOnTuesdayAsync()
    {
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>("Njord:Data:Folder", _socketPath + "-data")]);
        builder.Services.AddSingleton<IClock>(new ReplayClock(DayRange.StartOf(new DateOnly(2026, 12, 22))));
        builder.Services.AddSingleton<TimeProvider>(_time);
        builder.Services.AddSingleton<IRateCurveStore>(_store);
        builder.Services.AddSingleton(new HttpClient(_ecb, disposeHandler: false));
        _host = builder.Build();
        await _host.StartAsync(Cancellation);
    }

    private async Task<RateCurveHistory> NextSaveAsync()
        => await _store.Saves.ReadAsync(Cancellation).AsTask().WaitAsync(_patience, Cancellation);
}
