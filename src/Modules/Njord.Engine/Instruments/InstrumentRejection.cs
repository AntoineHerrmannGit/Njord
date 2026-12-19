using Njord.Domain.Instruments;

namespace Njord.Engine.Instruments;

/// <summary>
/// An instrument left out of the tradable universe of a session, with the reason. Reported to the user, who fixes the
/// reference data; trading goes on with the rest of the universe.
/// </summary>
/// <param name="Instrument">The instrument left out.</param>
/// <param name="InstrumentName">Its name, for display.</param>
/// <param name="Reason">Why it is left out.</param>
/// <param name="Message">Explanation for the user.</param>
public sealed record InstrumentRejection(InstrumentId Instrument, string InstrumentName, InstrumentRejectionReason Reason, string Message);
