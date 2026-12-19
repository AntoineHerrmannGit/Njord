using Njord.Domain.Time;

namespace Njord.Domain.Instruments;

/// <summary>
/// Links an external identifier to an instrument for a period: a ticker that changes, or an ISIN replaced after a
/// corporate action, closes one mapping and opens another, so history stays resolvable at any date. Mappings are kept
/// apart from <see cref="Instrument"/>; the reference data stores them and resolves an identifier at a date.
/// </summary>
public sealed record IdentifierMapping
{
    /// <summary>Creates a mapping.</summary>
    /// <exception cref="ArgumentException"><paramref name="instrument"/> is not assigned.</exception>
    public IdentifierMapping(InstrumentId instrument, InstrumentIdentifier identifier, ValidityPeriod validity)
    {
        if (!instrument.IsAssigned)
        {
            throw new ArgumentException("A mapping needs an assigned instrument.", nameof(instrument));
        }

        Instrument = instrument;
        Identifier = identifier ?? throw new ArgumentNullException(nameof(identifier));
        Validity = validity;
    }

    /// <summary>The instrument designated.</summary>
    public InstrumentId Instrument { get; }

    /// <summary>The external identifier.</summary>
    public InstrumentIdentifier Identifier { get; }

    /// <summary>The period during which the identifier designates the instrument.</summary>
    public ValidityPeriod Validity { get; }

    /// <summary>True when the identifier designates the instrument at <paramref name="asOf"/>.</summary>
    public bool AppliesAt(Timestamp asOf)
        => Validity.Contains(asOf);

    /// <summary>The same mapping, ended at <paramref name="until"/>, e.g. when a ticker changes.</summary>
    /// <exception cref="ArgumentException"><paramref name="until"/> is not after the start of the mapping.</exception>
    public IdentifierMapping EndAt(Timestamp until)
        => new(Instrument, Identifier, Validity.EndAt(until));

    /// <summary>The mapping, e.g. <c>TICKER:AAPL@XNAS → #1842 [..., open)</c>.</summary>
    public override string ToString()
        => $"{Identifier} → {Instrument} {Validity}";
}
