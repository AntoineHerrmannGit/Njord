using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Data.Sources;

/// <summary>Codes given by a table, the same on every day: enough until the instrument reference exists.</summary>
public sealed class FixedProviderCodes : IProviderCodes
{
    private readonly Dictionary<(DataSource Source, InstrumentId Instrument), string> _codes = [];

    /// <summary>Creates the table from the code of each instrument at each source.</summary>
    /// <exception cref="ArgumentException">An instrument has two codes at a source, or a code is blank.</exception>
    public FixedProviderCodes(IEnumerable<ProviderCode> codes)
    {
        ArgumentNullException.ThrowIfNull(codes);
        foreach (var code in codes)
        {
            if (string.IsNullOrWhiteSpace(code.Code))
            {
                throw new ArgumentException($"{code.Instrument} has a blank code at {code.Source}.", nameof(codes));
            }

            if (!_codes.TryAdd((code.Source, code.Instrument), code.Code))
            {
                throw new ArgumentException($"{code.Instrument} has two codes at {code.Source}.", nameof(codes));
            }
        }
    }

    /// <inheritdoc />
    public string? FindCode(InstrumentId instrument, DataSource source, DateOnly day)
        => _codes.GetValueOrDefault((source, instrument));
}
