using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Composition;
using Njord.Data.Rates;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Host;

namespace Njord.Business.Tests.Rates;

/// <summary>The curves the central banks publish are downloaded by the plugin of the Host, free and without key.</summary>
public sealed class OfficialRatesTests : IDisposable
{
    private static readonly DateOnly _day = new(2026, 12, 21);
    private static readonly Timestamp _nextNoon = DayRange.StartOf(new DateOnly(2026, 12, 22));
    private static readonly Timestamp _nextMonth = DayRange.StartOf(new DateOnly(2027, 1, 21));

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-official-rates-").FullName;
    private readonly EcbStub _ecb = new();

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _ecb.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Euro_curve_revised_by_the_ecb_keeps_both_versions()
    {
        // Given the ECB curve of a day, downloaded, then revised by the ECB and downloaded again
        using var host = CreateHost();
        var (id, provider) = EuroCurveOf(host);
        _ecb.PublishFlat(_day, 3.8);
        var first = await provider.FetchAsync(null, Cancellation);
        _ecb.PublishFlat(_day, 3.9);
        var second = await provider.FetchAsync(_day, Cancellation);

        // When both answers are recorded
        var history = RateCurveHistory.Empty(id).With(first.Curves, _nextNoon).With(second.Curves, _nextMonth);

        // Then the rates of each date of knowledge are found
        Assert.Equal(0.038, history.FindOn(_day, _nextNoon)!.Curve.ZeroRateAt(10), 1e-12);
        Assert.Equal(0.039, history.FindOn(_day)!.Curve.ZeroRateAt(10), 1e-12);
    }

    [Fact]
    public async Task Outage_of_the_ecb_is_told_and_gives_no_rate()
    {
        // Given the ECB out of order
        using var host = CreateHost();
        _ecb.IsDown = true;

        // When its curve is asked for
        var response = await EuroCurveOf(host).Provider.FetchAsync(null, Cancellation);

        // Then the user is told who failed, and there is no curve
        Assert.Contains("The ECB", response.Failure!.Message, StringComparison.Ordinal);
        Assert.Empty(response.Curves);
    }

    private static (RateCurveId Id, IRateCurveProvider Provider) EuroCurveOf(IHost host)
    {
        var id = host.Services.GetRequiredService<RateCurveReader>().DefaultCurveOf(new Currency("EUR"))!.Value;
        Assert.True(host.Services.GetRequiredService<IServiceFactory<RateCurveId, IRateCurveProvider>>().TryGet(id, out var provider));
        return (id, provider);
    }

    private IHost CreateHost()
    {
        var builder = HostComposition.CreateBuilder([], [new KeyValuePair<string, string?>("Njord:Data:Folder", _folder)]);
        builder.Services.AddSingleton(new HttpClient(_ecb, disposeHandler: false));
        return builder.Build();
    }
}
