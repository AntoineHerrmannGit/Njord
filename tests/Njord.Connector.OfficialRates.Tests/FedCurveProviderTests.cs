using Njord.Connector.OfficialRates.Tests.Fakes;

namespace Njord.Connector.OfficialRates.Tests;

public sealed class FedCurveProviderTests
{
    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Whole_history_is_read_with_its_two_models_and_days_without_rate_are_left_out()
    {
        // The figures of the Fed for these days, with the maturities 1, 2, 7 and 30 years only
        var file = File(
            "1961-06-14,3.91760612208239,-1.2779552459795,-1.94939709504669,0,0.339217585301823,-999.99,2.9825,3.3771,3.7612,NA",
            "1961-06-15,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA",
            "2008-03-21,8.27485413738876e-14,1,1,1,4.71413091397746,7.52277371629915,NA,NA,NA,NA",
            "2026-12-11,0.00271490779447161,4.68026266095866,-566.572267426386,577.476189401378,13.6772455356718,13.8484862423047,4.6589,4.6517,4.7783,5.4394");
        var provider = new FedCurveProvider(new FakePublisher().Publish("feds200628.csv", file).CreateDownload());

        var response = await provider.FetchAsync(null, Cancellation);

        Assert.Null(response.Failure);
        Assert.Equal([new DateOnly(1961, 6, 14), new DateOnly(2026, 12, 11)], response.Curves.Select(curve => curve.Day));
        var first = response.Curves[0].Curve;
        Assert.Equal(7, first.MaximumYears);
        Assert.Equal(0.029825, first.ZeroRateAt(1), 1e-6);
        var last = response.Curves[1].Curve;
        Assert.Equal(30, last.MaximumYears);
        Assert.Equal(0.054394, last.ZeroRateAt(30), 1e-6);
        Assert.Equal("USD.GOV.FED", provider.Curve.ToString());
    }

    [Fact]
    public async Task Rates_without_all_their_parameters_are_unreadable()
    {
        var file = File("2026-12-11,NA,4.68,-566.5,577.4,13.6,13.8,4.6589,4.6517,4.7783,5.4394");
        var provider = new FedCurveProvider(new FakePublisher().Publish("feds200628.csv", file).CreateDownload());

        var response = await provider.FetchAsync(null, Cancellation);

        Assert.Contains("no BETA0", response.Failure!.Message, StringComparison.Ordinal);
    }

    /// <summary>The file of the Fed: notes, then a header with the thirty maturities, those of the lines given filled in.</summary>
    private static string File(params string[] lines)
    {
        var maturities = Enumerable.Range(1, 30).ToList();
        var header = "Date,BETA0,BETA1,BETA2,BETA3,TAU1,TAU2," + string.Join(',', maturities.Select(years => $"SVENY{years:00}"));
        var completed = lines.Select(line =>
        {
            var cells = line.Split(',');
            var published = new Dictionary<int, string> { [1] = cells[7], [2] = cells[8], [7] = cells[9], [30] = cells[10] };
            return string.Join(',', cells.Take(7).Concat(maturities.Select(years => published.GetValueOrDefault(years, "NA"))));
        });
        return "\"Note: This is not an official release, and is subject to revision.\"\n\nSeries,Mnemonic(s)\n\n" + header + "\n" + string.Join('\n', completed) + "\n";
    }
}
