using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive;

/// <summary>Settings of the Massive connector.</summary>
/// <param name="Source">The source its series belong to, e.g. <c>MASSIVE</c>.</param>
/// <param name="BaseAddress">The REST API, <c>https://api.massive.com</c>.</param>
/// <param name="ApiKeySecret">Name of the API key in the secret provider.</param>
/// <param name="CallsPerMinute">The most calls a minute the plan allows: 5 on the free plan; null when unlimited.</param>
/// <param name="SettlingDelay">How long after the end of a UTC day Massive may still add to it.</param>
public sealed record MassiveOptions(
    DataSource Source,
    Uri BaseAddress,
    string ApiKeySecret,
    int? CallsPerMinute,
    TimeSpanNs SettlingDelay)
{
    /// <summary>The settings of the free plan: 5 calls a minute, a day settled six hours after its end.</summary>
    public static MassiveOptions FreePlan
        => new(
            new DataSource("MASSIVE"),
            new Uri("https://api.massive.com"),
            "massive.api_key",
            5,
            TimeSpanNs.FromSeconds(6 * 3_600));
}
