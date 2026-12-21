using System.Globalization;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Plugins.Abstractions;

namespace Njord.Connector.Massive;

/// <summary>
/// Reads <see cref="MassiveOptions"/> from the settings of the plugin, section <c>Njord:Plugins:massive</c>; a setting
/// left out keeps the value of the free plan.
/// </summary>
internal static class MassiveSettings
{
    public const string Source = "Source";
    public const string BaseAddress = "BaseAddress";
    public const string ApiKeySecret = "ApiKeySecret";
    public const string CallsPerMinute = "CallsPerMinute";
    public const string SettlingDelay = "SettlingDelay";

    private const long NanosecondsPerTick = 100;

    /// <exception cref="ArgumentException">A setting is malformed.</exception>
    public static MassiveOptions Read(IPluginSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var options = MassiveOptions.FreePlan;
        var source = settings.Find(Source);
        if (source is not null)
        {
            options = options with { Source = new DataSource(source) };
        }

        var baseAddress = settings.Find(BaseAddress);
        if (baseAddress is not null)
        {
            if (!Uri.TryCreate(baseAddress, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps)
            {
                throw new ArgumentException($"{BaseAddress} of the plugin '{settings.PluginId}' must be an https address, not '{baseAddress}'.", nameof(settings));
            }

            options = options with { BaseAddress = address };
        }

        var apiKeySecret = settings.Find(ApiKeySecret);
        if (apiKeySecret is not null)
        {
            options = options with { ApiKeySecret = apiKeySecret };
        }

        var callsPerMinute = settings.Find(CallsPerMinute);
        if (callsPerMinute is not null)
        {
            options = options with { CallsPerMinute = ReadCallsPerMinute(callsPerMinute, settings.PluginId) };
        }

        var settlingDelay = settings.Find(SettlingDelay);
        if (settlingDelay is not null)
        {
            if (!TimeSpan.TryParse(settlingDelay, CultureInfo.InvariantCulture, out var delay) || delay < TimeSpan.Zero)
            {
                throw new ArgumentException($"{SettlingDelay} of the plugin '{settings.PluginId}' must be a duration such as 06:00:00, not '{settlingDelay}'.", nameof(settings));
            }

            options = options with { SettlingDelay = new TimeSpanNs(delay.Ticks * NanosecondsPerTick) };
        }

        return options;
    }

    private static int? ReadCallsPerMinute(string text, string pluginId)
    {
        if (string.Equals(text, "unlimited", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var calls) || calls <= 0)
        {
            throw new ArgumentException($"{CallsPerMinute} of the plugin '{pluginId}' must be a positive number or 'unlimited', not '{text}'.", nameof(text));
        }

        return calls;
    }
}
