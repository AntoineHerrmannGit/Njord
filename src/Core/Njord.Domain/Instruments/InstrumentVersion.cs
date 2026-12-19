using Njord.Domain.Time;

namespace Njord.Domain.Instruments;

/// <summary>
/// One recorded statement of the reference data: the instrument was as described during <see cref="Validity"/>,
/// according to what Njord recorded at <see cref="RecordedAt"/>. Versions are never changed: a change of tick table,
/// lot size or name is a new version from its effective date, and a correction is a new version recorded later over
/// the same period, which takes precedence for any knowledge from its recording on.
/// </summary>
public sealed record InstrumentVersion
{
    /// <summary>Creates a version.</summary>
    public InstrumentVersion(Instrument instrument, ValidityPeriod validity, Timestamp recordedAt)
    {
        Instrument = Guard.NotNull(instrument);
        Validity = validity;
        RecordedAt = recordedAt;
    }

    /// <summary>The instrument as described during the period.</summary>
    public Instrument Instrument { get; }

    /// <summary>The period the description holds for (valid time).</summary>
    public ValidityPeriod Validity { get; }

    /// <summary>When Njord recorded the description (knowledge time).</summary>
    public Timestamp RecordedAt { get; }

    /// <summary>True when this version is known at <paramref name="at"/> and describes its instant.</summary>
    public bool AppliesAt(PointInTime at)
        => RecordedAt <= at.KnownAt && Validity.Contains(at.ValidAt);

    /// <summary>The version, e.g. <c>#1842 Apple Inc. (XNAS, USD) [..., open) recorded at ...</c>.</summary>
    public override string ToString()
        => $"{Instrument} {Validity} recorded at {RecordedAt}";
}
