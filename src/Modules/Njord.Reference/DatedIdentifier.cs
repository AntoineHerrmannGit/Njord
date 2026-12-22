using Njord.Domain.Instruments;

namespace Njord.Reference;

/// <summary>
/// An identifier of an instrument from one day, until another day if it ended, such as the ticker <c>FB</c> at Massive
/// from 2012-05-18 until 2022-06-09; the day <see cref="Until"/> is no longer covered.
/// </summary>
/// <param name="Identifier">The identifier.</param>
/// <param name="From">The first day it applies.</param>
/// <param name="Until">The first day it no longer applies; null while it still applies.</param>
public sealed record DatedIdentifier(InstrumentIdentifier Identifier, DateOnly From, DateOnly? Until)
{
    /// <summary>The day used when a provider does not know since when an identifier applies: as far back as the reference goes.</summary>
    public static DateOnly EarliestDay { get; } = new(1900, 1, 1);

    /// <summary>An identifier that applies from <see cref="EarliestDay"/> on.</summary>
    public static DatedIdentifier Always(InstrumentIdentifier identifier)
        => new(identifier, EarliestDay, null);

    /// <summary>An identifier that applies from <paramref name="from"/> on.</summary>
    public static DatedIdentifier Since(InstrumentIdentifier identifier, DateOnly from)
        => new(identifier, from, null);
}
