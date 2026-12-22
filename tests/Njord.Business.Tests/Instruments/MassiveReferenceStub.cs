using System.Net;
using System.Text;

namespace Njord.Business.Tests.Instruments;

/// <summary>The reference endpoints of Massive: each address answered as published, calls counted, the key checked.</summary>
internal sealed class MassiveReferenceStub : HttpMessageHandler
{
    public const string ApiKey = "reference-key";

    private readonly Dictionary<string, string> _answers = new(StringComparer.Ordinal);

    public int Calls { get; private set; }

    /// <summary>Publishes <paramref name="body"/> at <paramref name="address"/>, relative to https://api.massive.com/.</summary>
    public void Publish(string address, string body)
        => _answers[new Uri(new Uri("https://api.massive.com/"), address).AbsoluteUri] = body;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        if (request.Headers.Authorization?.Parameter != ApiKey)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("""{"status":"ERROR"}""") });
        }

        if (!_answers.TryGetValue(request.RequestUri!.AbsoluteUri, out var body))
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("""{"status":"NOT_FOUND"}""") });
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }
}
