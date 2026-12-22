using System.Collections.Frozen;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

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
    public const string IndexOptionRoots = "IndexOptionRoots";

    private const long NanosecondsPerTick = 100;

    /// <exception cref="ArgumentException">A setting is malformed.</exception>
    public static MassiveOptions Read(IConfiguration settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var pluginId = MassivePluginRegistration.PluginId;
        var options = MassiveOptions.FreePlan;
        var source = settings[Source];
        if (source is not null)
        {
            options = options with { Source = new DataSource(source) };
        }

        var baseAddress = settings[BaseAddress];
        if (baseAddress is not null)
        {
            if (!Uri.TryCreate(baseAddress, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps)
            {
                throw new ArgumentException($"{BaseAddress} of the plugin '{pluginId}' must be an https address, not '{baseAddress}'.", nameof(settings));
            }

            options = options with { BaseAddress = address };
        }

        var apiKeySecret = settings[ApiKeySecret];
        if (apiKeySecret is not null)
        {
            options = options with { ApiKeySecret = apiKeySecret };
        }

        var callsPerMinute = settings[CallsPerMinute];
        if (callsPerMinute is not null)
        {
            options = options with { CallsPerMinute = ReadCallsPerMinute(callsPerMinute, pluginId) };
        }

        var settlingDelay = settings[SettlingDelay];
        if (settlingDelay is not null)
        {
            if (!TimeSpan.TryParse(settlingDelay, CultureInfo.InvariantCulture, out var delay) || delay < TimeSpan.Zero)
            {
                throw new ArgumentException($"{SettlingDelay} of the plugin '{pluginId}' must be a duration such as 06:00:00, not '{settlingDelay}'.", nameof(settings));
            }

            options = options with { SettlingDelay = new TimeSpanNs(delay.Ticks * NanosecondsPerTick) };
        }

        var indexOptionRoots = settings.GetSection(IndexOptionRoots);
        if (indexOptionRoots.Exists())
        {
            options = options with { IndexOptionRoots = ReadIndexOptionRoots(indexOptionRoots, pluginId) };
        }

        return options;
    }

    private static FrozenDictionary<string, string> ReadIndexOptionRoots(IConfigurationSection section, string pluginId)
    {
        var indexOfRoot = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var setting in section.GetChildren())
        {
            var root = setting.Key;
            var index = setting.Value;
            if (!IsIndexCode(root) || !IsIndexCode(index))
            {
                throw new ArgumentException($"{IndexOptionRoots} of the plugin '{pluginId}' must give the index of each option root, such as \"SPXW\": \"SPX\", not \"{root}\": \"{index}\".", nameof(section));
            }

            indexOfRoot.Add(root, index!);
        }

        return indexOfRoot.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static bool IsIndexCode(string? code)
        => NjordSymbol.TryParse($"IDX:{code}", out _);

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
