using System.Net;
using System.Text;

namespace Njord.Business.Tests.MarketData;

/// <summary>The REST API of Massive as the free plan serves it: minute bars of the days it has, and calls counted.</summary>
internal sealed class MassiveStub : HttpMessageHandler
{
    private readonly List<(long StartMillisecond, string Json)> _bars = [];

    public int Calls { get; private set; }

    /// <summary>The tickers asked, in order.</summary>
    public List<string> Tickers { get; } = [];

    /// <summary>Publishes a minute bar starting at <paramref name="startMillisecond"/>.</summary>
    public void PublishBar(long startMillisecond, decimal close)
        => _bars.Add((startMillisecond, FormattableString.Invariant($$"""{"t":{{startMillisecond}},"o":{{close}},"h":{{close}},"l":{{close}},"c":{{close}},"v":100}""")));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        if (request.Headers.Authorization?.Parameter != "free-plan-key")
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("""{"status":"ERROR"}""") });
        }

        // .../ticker/{ticker}/range/1/minute/{from}/{to}?...
        var segments = request.RequestUri!.AbsolutePath.Split('/');
        Tickers.Add(segments[^6]);
        var from = long.Parse(segments[^2], System.Globalization.CultureInfo.InvariantCulture);
        var to = long.Parse(segments[^1], System.Globalization.CultureInfo.InvariantCulture);
        var results = string.Join(',', _bars.Where(bar => bar.StartMillisecond >= from && bar.StartMillisecond <= to).OrderBy(bar => bar.StartMillisecond).Select(bar => bar.Json));
        var body = $$"""{"status":"OK","adjusted":false,"results":[{{results}}]}""";
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }
}
