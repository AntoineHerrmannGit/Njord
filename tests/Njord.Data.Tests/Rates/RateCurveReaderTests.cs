using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Data.Rates;
using Njord.Data.Tests.Fakes;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Rates;
using Njord.Domain.Time;

namespace Njord.Data.Tests.Rates;

public sealed class RateCurveReaderTests
{
    private static readonly Currency _euro = new("EUR");
    private static readonly RateCurveId _allGovernments = new(_euro, "ALL", new DataSource("ECB"));

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Currency_alone_means_the_curve_configured_for_it()
    {
        var store = new FakeRateCurveStore();
        var published = new PublishedRateCurve(new DateOnly(2026, 12, 21), new ParYieldCurve([new ParYield(10, 3.84)]));
        await store.SaveAsync(RateCurveHistory.Empty(_allGovernments).With([published], Timestamp.UnixEpoch), Cancellation);
        using var container = Compose(store, "EUR.ALL.ECB");
        var reader = container.GetRequiredService<RateCurveReader>();

        var history = await reader.LoadDefaultAsync(_euro, Cancellation);

        Assert.Equal(_allGovernments, history?.Id);
        Assert.Single(history!.Versions);
        Assert.Single((await reader.LoadAsync(_allGovernments, Cancellation)).Versions);
    }

    [Fact]
    public async Task Currency_without_a_configured_curve_has_none()
    {
        using var container = Compose(new FakeRateCurveStore(), "EUR.ALL.ECB");

        Assert.Null(await container.GetRequiredService<RateCurveReader>().LoadDefaultAsync(new Currency("JPY"), Cancellation));
    }

    [Theory]
    [InlineData("ECB")]
    [InlineData("USD.GOV.FED")]
    public void Wrong_configuration_is_told_with_its_setting(string configured)
    {
        using var container = Compose(new FakeRateCurveStore(), configured);
        var reader = container.GetRequiredService<RateCurveReader>();

        var exception = Assert.Throws<InvalidOperationException>(() => reader.DefaultCurveOf(_euro));

        Assert.Contains("Njord:Data:DefaultRateCurves:EUR", exception.Message, StringComparison.Ordinal);
    }

    private static ServiceProvider Compose(IRateCurveStore store, string euroCurve)
    {
        var section = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("DefaultRateCurves:EUR", euroCurve)])
            .Build();
        return new ServiceCollection()
            .AddSingleton(store)
            .AddSingleton<IClock>(new ReplayClock(Timestamp.UnixEpoch))
            .AddRateCurves(section)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }
}
