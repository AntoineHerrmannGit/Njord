using System.Net;
using Njord.Data.Sources;

namespace Njord.Connector.Massive;

/// <summary>What an answer of Massive other than a success means for Njord.</summary>
internal static class MassiveFailures
{
    private const int MessageLength = 300;

    /// <summary>The failure an HTTP status of Massive stands for, with what Massive said.</summary>
    public static ProviderFailure FromStatus(HttpStatusCode status, string body)
    {
        var said = string.IsNullOrWhiteSpace(body) ? string.Empty : $": {Shorten(body)}";
        var code = (int)status;
        if (status == HttpStatusCode.Unauthorized)
        {
            return new ProviderFailure(ProviderFailureReason.Unauthorized, $"Massive refused the API key ({code}){said}");
        }

        if (status == HttpStatusCode.Forbidden)
        {
            return new ProviderFailure(ProviderFailureReason.NotCovered, $"The Massive plan does not include this data ({code}){said}");
        }

        if (status == HttpStatusCode.TooManyRequests)
        {
            return new ProviderFailure(ProviderFailureReason.RateLimited, $"Massive asks to wait before calling again ({code}){said}");
        }

        if (status == HttpStatusCode.NotFound)
        {
            return new ProviderFailure(ProviderFailureReason.NotCovered, $"Massive does not know this ticker ({code}){said}");
        }

        return new ProviderFailure(ProviderFailureReason.Unavailable, $"Massive failed to answer ({code}){said}");
    }

    private static string Shorten(string body)
    {
        var text = body.Trim();
        return text.Length <= MessageLength ? text : $"{text[..MessageLength]}…";
    }
}
