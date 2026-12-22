using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Data.Rates;
using Njord.Data.Sources;
using Njord.Data.Tests.Fakes;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Rates;
using Njord.Domain.Time;

namespace Njord.Data.Tests.Rates;

public sealed class RateCurveUpdateTests : IDisposable
{
    private static readonly RateCurveId _euro = new(new Currency("EUR"), "ALL", new DataSource("ECB"));
    private static readonly DateOnly _friday = new(2026, 12, 18);
    private static readonly DateOnly _monday = new(2026, 12, 21);

    private readonly FakeRateCurveStore _store = new();
    private readonly FakeRateCurveProvider _ecb = new(_euro);
    private readonly ReplayClock _clock = new(DayRange.StartOf(new DateOnly(2026, 12, 22)));
    private readonly ServiceProvider _container;
    private readonly RateCurveUpdate _update;

    public RateCurveUpdateTests()
    {
        var services = new ServiceCollection();
        services.AddRateCurves(new ConfigurationBuilder().Build().GetSection("Data"));
        services.AddSingleton<IRateCurveStore>(_store);
        services.AddSingleton<IRateCurveProvider>(_ecb);
        services.AddSingleton<IClock>(_clock);
        _container = services.BuildServiceProvider();
        _update = _container.GetRequiredService<RateCurveUpdate>();
    }

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public void Dispose()
        => _container.Dispose();

    [Fact]
    public async Task First_update_asks_for_everything_and_the_next_for_the_last_thirty_days()
    {
        _ecb.Answer = Published((_friday, 3.80));
        var first = await _update.UpdateAsync(_euro, wholeHistory: false, Cancellation);
        _ecb.Answer = Published((_friday, 3.81), (_monday, 3.84));
        var second = await _update.UpdateAsync(_euro, wholeHistory: false, Cancellation);

        Assert.Equal(new RateCurveUpdateReport(_euro, 1, 0, _friday, null), first);
        Assert.Equal(new RateCurveUpdateReport(_euro, 1, 1, _monday, null), second);
        Assert.Equal([null, new DateOnly(2026, 11, 18)], _ecb.AskedFrom);
        Assert.Equal(3, (await _store.LoadAsync(_euro, Cancellation)).Versions.Count);
    }

    [Fact]
    public async Task Whole_history_can_be_asked_for_again()
    {
        _ecb.Answer = Published((_friday, 3.80));
        await _update.UpdateAsync(_euro, wholeHistory: false, Cancellation);

        var again = await _update.UpdateAsync(_euro, wholeHistory: true, Cancellation);

        Assert.Equal(new RateCurveUpdateReport(_euro, 0, 0, _friday, null), again);
        Assert.Equal([null, null], _ecb.AskedFrom);
    }

    [Fact]
    public async Task Failure_of_the_source_leaves_the_history_and_its_last_check_untouched()
    {
        _ecb.Answer = Published((_friday, 3.80));
        await _update.UpdateAsync(_euro, wholeHistory: false, Cancellation);
        var before = await _store.LoadAsync(_euro, Cancellation);
        _ecb.Answer = RateCurveResponse.Failed(new ProviderFailure(ProviderFailureReason.Unavailable, "The ECB is out of order."));

        var report = await _update.UpdateAsync(_euro, wholeHistory: false, Cancellation);

        Assert.Equal(new RateCurveUpdateReport(_euro, 0, 0, _friday, "The ECB is out of order."), report);
        Assert.Same(before, await _store.LoadAsync(_euro, Cancellation));
    }

    [Fact]
    public async Task Curve_is_outdated_a_day_after_the_last_answer_and_never_when_nobody_loaded_it()
    {
        Assert.False(await _update.IsLoadedAndOutdatedAsync(_euro, Cancellation));

        _ecb.Answer = Published((_friday, 3.80));
        await _update.UpdateAsync(_euro, wholeHistory: false, Cancellation);
        Assert.False(await _update.IsLoadedAndOutdatedAsync(_euro, Cancellation));

        _clock.TryAdvanceTo(DayRange.StartOf(new DateOnly(2026, 12, 23)));
        Assert.True(await _update.IsLoadedAndOutdatedAsync(_euro, Cancellation));
    }

    [Fact]
    public async Task Curve_nobody_publishes_is_not_updated()
    {
        var unknown = new RateCurveId(new Currency("JPY"), "GOV", new DataSource("BOJ"));

        var report = await _update.UpdateAsync(unknown, wholeHistory: false, Cancellation);

        Assert.Contains("JPY.GOV.BOJ", report.Failure, StringComparison.Ordinal);
        Assert.Equal([_euro], _update.Curves);
    }

    private static RateCurveResponse Published(params (DateOnly Day, double Percent)[] curves)
        => RateCurveResponse.Published(curves.Select(curve => new PublishedRateCurve(curve.Day, new ParYieldCurve([new ParYield(10, curve.Percent)]))).ToList());
}
