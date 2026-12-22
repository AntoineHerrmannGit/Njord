using System.Net;

namespace Njord.Connector.OfficialRates.Tests.Fakes;

/// <summary>The site of a publisher: files by a part of their address, 404 for the others; the addresses asked are kept.</summary>
internal sealed class FakePublisher : HttpMessageHandler
{
    private readonly List<(string AddressPart, string Content)> _files = [];

    /// <summary>The addresses asked, in order.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>The status of every answer when the site is out of order; null when it works.</summary>
    public HttpStatusCode? Outage { get; set; }

    /// <summary>True when the site cannot be reached at all.</summary>
    public bool IsUnreachable { get; set; }

    public FakePublisher Publish(string addressPart, string content)
    {
        _files.Add((addressPart, content));
        return this;
    }

    public CurveDownload CreateDownload()
        => new(new HttpClient(this));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!.AbsoluteUri;
        Asked.Add(address);
        if (IsUnreachable)
        {
            throw new HttpRequestException("no such host");
        }

        if (Outage is not null)
        {
            return Task.FromResult(new HttpResponseMessage(Outage.Value));
        }

        var content = _files.Where(file => address.Contains(file.AddressPart, StringComparison.Ordinal)).Select(file => file.Content).FirstOrDefault();
        return Task.FromResult(content is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content) });
    }
}
