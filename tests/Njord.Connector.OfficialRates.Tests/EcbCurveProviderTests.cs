using Njord.Connector.OfficialRates.Tests.Fakes;

namespace Njord.Connector.OfficialRates.Tests;

public sealed class EcbCurveProviderTests
{
    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Parameters_of_a_day_are_gathered_into_its_curve()
    {
        var publisher = new FakePublisher().Publish("G_N_A", File(("BETA0", "1.6511221265"), ("BETA1", "1.0182126095"), ("BETA2", "1.7941013869"), ("BETA3", "6.3777192123"), ("TAU1", "0.9671439416"), ("TAU2", "15.917105409")));
        var provider = new EcbBestRatedCurveProvider(publisher.CreateDownload());

        var response = await provider.FetchAsync(null, Cancellation);

        var published = Assert.Single(response.Curves);
        Assert.Equal(new DateOnly(2026, 12, 21), published.Day);
        Assert.Equal(0.032558361778, published.Curve.ZeroRateAt(10), 1e-9);
        Assert.Equal("EUR.AAA.ECB", provider.Curve.ToString());
        Assert.DoesNotContain("startPeriod", Assert.Single(publisher.Asked), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_the_days_wanted_are_asked_for()
    {
        var publisher = new FakePublisher();
        var provider = new EcbAllGovernmentsCurveProvider(publisher.CreateDownload());

        await provider.FetchAsync(new DateOnly(2026, 12, 18), Cancellation);

        var address = Assert.Single(publisher.Asked);
        Assert.Contains("G_N_C", address, StringComparison.Ordinal);
        Assert.EndsWith("&startPeriod=2026-12-18", address, StringComparison.Ordinal);
        Assert.Equal("EUR.ALL.ECB", provider.Curve.ToString());
    }

    [Fact]
    public async Task Day_with_a_missing_parameter_is_unreadable()
    {
        var publisher = new FakePublisher().Publish("G_N_C", File(("BETA0", "1.65")));

        var response = await new EcbAllGovernmentsCurveProvider(publisher.CreateDownload()).FetchAsync(null, Cancellation);

        Assert.Contains("2026-12-21 has no BETA1", response.Failure!.Message, StringComparison.Ordinal);
    }

    private static string File(params (string Name, string Value)[] parameters)
        => "KEY,FREQ,DATA_TYPE_FM,TIME_PERIOD,OBS_VALUE\r\n"
            + string.Concat(parameters.Select(parameter => $"YC.B.{parameter.Name},B,{parameter.Name},2026-12-21,{parameter.Value}\r\n"));
}
