namespace Njord.Engine.Instruments;

/// <summary>Why an instrument is left out of the tradable universe of a session.</summary>
public enum InstrumentRejectionReason
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>The instrument has no trading rules: an index, or an instrument known only for research.</summary>
    NotTradable = 1,

    /// <summary>The multiplier has more than six decimal places, or is out of range, for its fixed-point form.</summary>
    UnsupportedMultiplier = 2,

    /// <summary>Another instrument with the same identifier is already in the universe.</summary>
    DuplicateInstrument = 3,
}
