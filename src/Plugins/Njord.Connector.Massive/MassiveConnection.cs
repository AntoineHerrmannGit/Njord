using System.Net.Http.Headers;
using System.Text.Json;
using Njord.Data.Sources;
using Njord.Domain.Time;
using Njord.Security.Secrets;

namespace Njord.Connector.Massive;

/// <summary>
/// The access to the REST API of Massive shared by the connectors of the plugin: one pace of calls for the plan, the
/// API key in a header and never in an address, and no call to another server than the configured one, even when an
/// answer points there.
/// </summary>
public sealed class MassiveConnection
{
    private readonly HttpClient _http;
    private readonly ISecretProvider _secrets;
    private readonly CallPacer _pacer;
    private readonly Uri _baseAddress;

    /// <summary>
    /// Creates the access with the options read from the settings of the plugin by <see cref="MassivePluginRegistration"/>;
    /// <paramref name="http"/> is owned by the process.
    /// </summary>
    public MassiveConnection(HttpClient http, MassiveOptions options, ISecretProvider secrets, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(options);
        _http = http;
        _secrets = secrets;
        Options = options;
        Clock = clock;
        _pacer = new CallPacer(options.CallsPerMinute);
        _baseAddress = options.BaseAddress.AbsoluteUri.EndsWith('/') ? options.BaseAddress : new Uri($"{options.BaseAddress.AbsoluteUri}/");
    }

    /// <summary>The options of the plugin.</summary>
    public MassiveOptions Options { get; }

    internal IClock Clock { get; }

    /// <summary>Why there is no API key, for the user.</summary>
    internal string MissingKeyMessage
        => $"No API key for Massive: add the secret '{Options.ApiKeySecret}' to the secrets of Njord.";

    /// <summary>The API key from the secrets; null when there is none.</summary>
    internal Task<string?> FindApiKeyAsync(CancellationToken cancellationToken)
        => _secrets.FindSecretAsync(Options.ApiKeySecret, cancellationToken);

    /// <summary>The address of <paramref name="relative"/>, such as <c>v3/reference/tickers?ticker=AAPL</c>, on the configured server.</summary>
    internal Uri Address(string relative)
        => new(_baseAddress, relative);

    /// <summary>
    /// Calls <paramref name="address"/> in its turn, and reads the JSON answer with <paramref name="read"/>. An answer
    /// that breaks the documentation is a failure of the source, not a bug of Njord.
    /// </summary>
    internal async Task<MassiveAnswer<T>> GetAsync<T>(Uri address, string apiKey, Func<JsonElement, T> read, CancellationToken cancellationToken)
    {
        if (Uri.Compare(address, _baseAddress, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) != 0)
        {
            var message = $"Massive sent the next page to another server, {address.Host}: the API key is not sent there.";
            return MassiveAnswer<T>.Failed(new ProviderFailure(ProviderFailureReason.Unavailable, message));
        }

        await WaitForTurnAsync(cancellationToken).ConfigureAwait(false);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            return MassiveAnswer<T>.Failed(MassiveFailures.Unreachable(exception.Message));
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return MassiveAnswer<T>.Failed(MassiveFailures.Unreachable("no answer in time"));
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                return MassiveAnswer<T>.Failed(MassiveFailures.FromStatus(response.StatusCode, body));
            }

            try
            {
                var content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                await using (content.ConfigureAwait(false))
                {
                    using var document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken).ConfigureAwait(false);
                    return MassiveAnswer<T>.Read(read(document.RootElement));
                }
            }
            catch (Exception exception) when (MassiveFailures.IsUnreadable(exception))
            {
                return MassiveAnswer<T>.Failed(MassiveFailures.Unreadable(exception));
            }
        }
    }

    private async Task WaitForTurnAsync(CancellationToken cancellationToken)
    {
        var wait = _pacer.Reserve(Clock.Now);
        if (wait > TimeSpanNs.Zero)
        {
            await Task.Delay(wait.ToTimeSpan(), cancellationToken).ConfigureAwait(false);
        }
    }
}
