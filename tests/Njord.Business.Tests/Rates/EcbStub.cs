using System.Collections.Concurrent;
using System.Net;

namespace Njord.Business.Tests.Rates;

/// <summary>The data service of the ECB, with the curve of one day, which it can revise, or out of order.</summary>
internal sealed class EcbStub : HttpMessageHandler
{
    private string _file = string.Empty;

    /// <summary>The addresses asked, in order.</summary>
    public ConcurrentQueue<string> Asked { get; } = [];

    /// <summary>One count for each answer given, to wait for them.</summary>
    public SemaphoreSlim Answers { get; } = new(0);

    /// <summary>True when the service does not answer.</summary>
    public bool IsDown { get; set; }

    /// <summary>Publishes a flat curve of <paramref name="percent"/> for <paramref name="day"/>, in place of the earlier one.</summary>
    public void PublishFlat(DateOnly day, double percent)
    {
        (string Name, double Value)[] parameters = [("BETA0", percent), ("BETA1", 0), ("BETA2", 0), ("BETA3", 0), ("TAU1", 1), ("TAU2", 2)];
        var lines = parameters.Select(parameter => FormattableString.Invariant($"YC.{parameter.Name},{parameter.Name},{day:yyyy-MM-dd},{parameter.Value}"));
        _file = "KEY,DATA_TYPE_FM,TIME_PERIOD,OBS_VALUE\n" + string.Join('\n', lines);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Asked.Enqueue(request.RequestUri!.AbsoluteUri);
        var isServed = !IsDown && request.RequestUri.Host == "data-api.ecb.europa.eu";
        var response = isServed
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_file) }
            : new HttpResponseMessage(HttpStatusCode.GatewayTimeout);
        Answers.Release();
        return Task.FromResult(response);
    }

    protected override void Dispose(bool disposing)
    {
        Answers.Dispose();
        base.Dispose(disposing);
    }
}
