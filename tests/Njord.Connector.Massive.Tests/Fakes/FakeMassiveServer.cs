using System.Net;
using System.Text;

namespace Njord.Connector.Massive.Tests.Fakes;

/// <summary>
/// Stands for the REST API of Massive: answers each address with a recorded response, keeps the requests it received,
/// and answers 404 to any other address.
/// </summary>
internal sealed class FakeMassiveServer : HttpMessageHandler
{
    private readonly Dictionary<string, RecordedResponse> _responses = new(StringComparer.Ordinal);

    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>Answers <paramref name="address"/>, absolute or relative to https://api.massive.com/, with a body.</summary>
    public void Answer(string address, string body, HttpStatusCode status = HttpStatusCode.OK)
        => _responses[Absolute(address)] = new RecordedResponse(status, body);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        var found = _responses.TryGetValue(request.RequestUri!.AbsoluteUri, out var recorded);
        var response = new HttpResponseMessage(found ? recorded!.Status : HttpStatusCode.NotFound)
        {
            Content = new StringContent(found ? recorded!.Body : """{"status":"NOT_FOUND"}""", Encoding.UTF8, "application/json"),
        };
        return Task.FromResult(response);
    }

    private static string Absolute(string address)
        => new Uri(new Uri("https://api.massive.com/"), address).AbsoluteUri;
}
