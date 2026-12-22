using System.Net;
using System.Text;
using Njord.Domain.Time;

namespace Njord.Business.Tests.MarketData;

/// <summary>The REST API of Massive as the free plan serves it: minute bars of the days it has, splits and dividends, and calls counted.</summary>
internal sealed class MassiveStub : HttpMessageHandler
{
    private readonly List<(long StartMillisecond, string Json)> _bars = [];

    private readonly List<string> _futureBars = [];
    private readonly List<string> _splits = [];
    private readonly List<string> _dividends = [];

    /// <summary>The calls for bars.</summary>
    public int Calls { get; private set; }

    /// <summary>The calls for splits and dividends.</summary>
    public int CorporateActionCalls { get; private set; }

    /// <summary>True when the splits and dividends are out of order at Massive, while the bars are served.</summary>
    public bool CorporateActionsAreDown { get; set; }

    /// <summary>The tickers asked, in order.</summary>
    public List<string> Tickers { get; } = [];

    /// <summary>Publishes a minute bar starting at <paramref name="startMillisecond"/>.</summary>
    public void PublishBar(long startMillisecond, decimal close)
        => _bars.Add((startMillisecond, FormattableString.Invariant($$"""{"t":{{startMillisecond}},"o":{{close}},"h":{{close}},"l":{{close}},"c":{{close}},"v":100}""")));

    /// <summary>Publishes a minute bar of a future, which Massive serves apart from the shares.</summary>
    public void PublishFutureBar(Timestamp start, decimal close, int contracts)
        => _futureBars.Add(FormattableString.Invariant($$"""{"window_start":{{start.Nanoseconds}},"open":{{close}},"high":{{close}},"low":{{close}},"close":{{close}},"volume":{{contracts}}}"""));

    /// <summary>Publishes a split: <paramref name="to"/> shares for each share held.</summary>
    public void PublishSplit(DateOnly day, int to)
        => _splits.Add(FormattableString.Invariant($$"""{"adjustment_type":"forward_split","execution_date":"{{day:yyyy-MM-dd}}","split_from":1,"split_to":{{to}}}"""));

    /// <summary>Publishes a dividend in dollars.</summary>
    public void PublishDividend(DateOnly day, decimal amount)
        => _dividends.Add(FormattableString.Invariant($$"""{"cash_amount":{{amount}},"currency":"USD","ex_dividend_date":"{{day:yyyy-MM-dd}}","pay_date":"{{day:yyyy-MM-dd}}"}"""));

    private static Task<HttpResponseMessage> Answer(IEnumerable<string> results)
    {
        var body = $$"""{"status":"OK","adjusted":false,"results":[{{string.Join(',', results)}}]}""";
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Headers.Authorization?.Parameter != "free-plan-key")
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("""{"status":"ERROR"}""") });
        }

        var path = request.RequestUri!.AbsolutePath;
        if (path.StartsWith("/stocks/v1/", StringComparison.Ordinal))
        {
            CorporateActionCalls++;
            if (CorporateActionsAreDown)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("""{"status":"ERROR"}""") });
            }

            return Answer(path.EndsWith("splits", StringComparison.Ordinal) ? _splits : _dividends);
        }

        Calls++;

        if (path.StartsWith("/futures/v1/aggs/", StringComparison.Ordinal))
        {
            Tickers.Add(path.Split('/')[^1]);
            return Answer(_futureBars);
        }

        // .../ticker/{ticker}/range/1/minute/{from}/{to}?...
        var segments = path.Split('/');
        Tickers.Add(segments[^6]);
        var from = long.Parse(segments[^2], System.Globalization.CultureInfo.InvariantCulture);
        var to = long.Parse(segments[^1], System.Globalization.CultureInfo.InvariantCulture);
        return Answer(_bars.Where(bar => bar.StartMillisecond >= from && bar.StartMillisecond <= to).OrderBy(bar => bar.StartMillisecond).Select(bar => bar.Json));
    }
}
