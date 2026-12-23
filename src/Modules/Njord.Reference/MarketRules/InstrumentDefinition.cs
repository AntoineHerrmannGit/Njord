using Njord.Domain.Instruments;

namespace Njord.Reference.MarketRules;

/// <summary>The full definition of an instrument, or why there is none, for the user.</summary>
public sealed record InstrumentDefinition
{
    private InstrumentDefinition(Instrument? instrument, string? rejection)
    {
        Instrument = instrument;
        Rejection = rejection;
    }

    /// <summary>The instrument; null when it cannot be defined.</summary>
    public Instrument? Instrument { get; }

    /// <summary>What is missing, and where to add it; null when the instrument is defined.</summary>
    public string? Rejection { get; }

    /// <summary>The definition <paramref name="instrument"/>.</summary>
    public static InstrumentDefinition Of(Instrument instrument)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        return new InstrumentDefinition(instrument, null);
    }

    /// <summary>No definition, because of <paramref name="reason"/>.</summary>
    public static InstrumentDefinition Refused(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new InstrumentDefinition(null, reason);
    }
}
