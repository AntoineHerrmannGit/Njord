using System.Net;
using System.Text.Json;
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

    /// <summary>Massive cannot be reached, for <paramref name="reason"/>.</summary>
    public static ProviderFailure Unreachable(string reason)
        => new(ProviderFailureReason.Unavailable, $"Massive cannot be reached: {reason}.");

    /// <summary>Massive answered what Njord cannot read.</summary>
    public static ProviderFailure Unreadable(Exception exception)
        => new(ProviderFailureReason.Unavailable, $"Massive returned data Njord cannot read: {exception.Message}");

    /// <summary>
    /// True when <paramref name="exception"/> comes from data of the vendor that breaks the documentation or a rule of
    /// the domain (a bar whose high is under its low): an expected failure of the source, not a bug of Njord.
    /// </summary>
    public static bool IsUnreadable(Exception exception)
        => exception is JsonException or InvalidDataException or FormatException or OverflowException or ArgumentException
            or InvalidOperationException or KeyNotFoundException;

    private static string Shorten(string body)
    {
        var text = body.Trim();
        return text.Length <= MessageLength ? text : $"{text[..MessageLength]}…";
    }
}
