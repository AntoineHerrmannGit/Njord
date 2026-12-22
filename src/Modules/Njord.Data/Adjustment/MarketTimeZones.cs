using Microsoft.Extensions.Options;
using Njord.Domain.Instruments;
using Njord.Reference;

namespace Njord.Data.Adjustment;

/// <summary>Finds the days of the market an instrument trades on, from its country and the time zones configured.</summary>
internal sealed class MarketTimeZones
{
    private readonly IOptions<MarketTimeZoneOptions> _options;
    private readonly InstrumentReference _reference;

    public MarketTimeZones(IOptions<MarketTimeZoneOptions> options, InstrumentReference reference)
    {
        _options = options;
        _reference = reference;
    }

    /// <summary>
    /// The days of the market of <paramref name="instrument"/>; UTC days for an instrument whose symbol has no country,
    /// such as an index: it has no corporate action.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The reference lacks the instrument, or the configuration its country: a guess would adjust the wrong evening.
    /// </exception>
    public async Task<MarketDays> DaysOfAsync(InstrumentId instrument, CancellationToken cancellationToken)
    {
        var entry = await _reference.FindEntryAsync(instrument, cancellationToken).ConfigureAwait(false);
        if (entry is null)
        {
            throw new InvalidOperationException($"{instrument} is not in the instrument reference: its series cannot be adjusted.");
        }

        var country = entry.LatestSymbol.Country;
        if (country is null)
        {
            return new MarketDays(TimeZoneInfo.Utc);
        }

        if (!_options.Value.MarketTimeZones.TryGetValue(country, out var timeZone))
        {
            throw new InvalidOperationException($"No time zone for the market of {entry.LatestSymbol}: add Njord:Data:MarketTimeZones:{country} to the configuration.");
        }

        return new MarketDays(TimeZoneInfo.FindSystemTimeZoneById(timeZone));
    }
}
