using Njord.Domain.Instruments;

namespace Njord.Reference;

/// <summary>What became of a change to the reference: the instrument it concerns, or why it was refused.</summary>
public sealed record RegistrationResult
{
    private RegistrationResult(InstrumentId instrument, string? rejection)
    {
        Instrument = instrument;
        Rejection = rejection;
    }

    /// <summary>The instrument registered or changed; <see cref="InstrumentId.None"/> when refused.</summary>
    public InstrumentId Instrument { get; }

    /// <summary>Why the change was refused, for the user; null when it was made.</summary>
    public string? Rejection { get; }

    /// <summary>True when the change was made.</summary>
    public bool IsDone
        => Rejection is null;

    /// <summary>The change was made to <paramref name="instrument"/>.</summary>
    public static RegistrationResult Done(InstrumentId instrument)
        => new(instrument, null);

    /// <summary>The change was refused, for <paramref name="reason"/>.</summary>
    public static RegistrationResult Refused(string reason)
        => new(InstrumentId.None, reason);
}
