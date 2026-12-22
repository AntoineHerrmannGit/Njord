using System.Net;
using Njord.Data.Rates;
using Njord.Data.Sources;

namespace Njord.Connector.OfficialRates;

/// <summary>
/// Downloads a file of curves and reads it. A file that breaks the documentation of its publisher is a
/// failure of the source, not a bug of Njord.
/// </summary>
internal sealed class CurveDownload
{
    private readonly HttpClient _http;

    /// <summary>Creates the download; <paramref name="http"/> is owned by the process.</summary>
    public CurveDownload(HttpClient http)
    {
        _http = http;
    }

    /// <summary>
    /// The curves <paramref name="read"/> finds at <paramref name="address"/>. A file that does not exist is a failure
    /// of reason <see cref="ProviderFailureReason.NotCovered"/>.
    /// </summary>
    /// <param name="publisher">The publisher, for the messages.</param>
    /// <param name="address">The file.</param>
    /// <param name="read">Reads the curves of the file.</param>
    /// <param name="cancellationToken">Cancels the download.</param>
    public async Task<RateCurveResponse> GetAsync(
        string publisher, Uri address, Func<TextReader, IReadOnlyList<PublishedRateCurve>> read, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _http.GetAsync(address, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return Failed(ReasonOf(response.StatusCode), $"{publisher} did not give {address} ({(int)response.StatusCode}).");
            }

            var content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var reader = new StreamReader(content);
            return RateCurveResponse.Published(read(reader));
        }
        catch (HttpRequestException exception)
        {
            return Failed(ProviderFailureReason.Unavailable, $"{publisher} cannot be reached: {exception.Message}");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failed(ProviderFailureReason.Unavailable, $"{publisher} gave no answer in time.");
        }
        catch (Exception exception) when (exception is InvalidDataException or FormatException or OverflowException or ArgumentException)
        {
            return Failed(ProviderFailureReason.Unavailable, $"{publisher} returned data Njord cannot read: {exception.Message}");
        }
    }

    private static ProviderFailureReason ReasonOf(HttpStatusCode status)
    {
        switch (status)
        {
            case HttpStatusCode.NotFound:
                return ProviderFailureReason.NotCovered;
            case HttpStatusCode.TooManyRequests:
                return ProviderFailureReason.RateLimited;
            default:
                return ProviderFailureReason.Unavailable;
        }
    }

    private static RateCurveResponse Failed(ProviderFailureReason reason, string message)
        => RateCurveResponse.Failed(new ProviderFailure(reason, message));
}
