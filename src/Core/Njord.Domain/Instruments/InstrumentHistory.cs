using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Njord.Domain.Time;

namespace Njord.Domain.Instruments;

/// <summary>
/// The bitemporal history of one instrument: every <see cref="InstrumentVersion"/> recorded for it, append-only. For a
/// <see cref="PointInTime"/>, the version that applies is the one recorded last among those known then and valid at the
/// instant described; a correction thus never erases what was known before it. For any instant of knowledge, the known
/// versions cover one period without gap, so every instant of that period has exactly one version.
/// </summary>
public sealed class InstrumentHistory
{
    /// <summary>Creates a history from its versions, in any order.</summary>
    /// <exception cref="ArgumentException">
    /// No version, versions of different instruments, two versions recorded at the same instant over overlapping periods,
    /// or a gap in the periods known at some instant.
    /// </exception>
    public InstrumentHistory(IReadOnlyList<InstrumentVersion> versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        if (versions.Count == 0)
        {
            throw new ArgumentException("A history needs at least one version.", nameof(versions));
        }

        foreach (var version in versions)
        {
            ArgumentNullException.ThrowIfNull(version, nameof(versions));
        }

        var id = versions[0].Instrument.Id;
        if (versions.Any(version => version.Instrument.Id != id))
        {
            throw new ArgumentException($"Every version of a history describes the same instrument ({id}).", nameof(versions));
        }

        var byRecording = versions.OrderBy(version => version.RecordedAt).ToArray();
        var error = FindRecordingError(byRecording) ?? FindGap(byRecording);
        if (error is not null)
        {
            throw new ArgumentException(error, nameof(versions));
        }

        Id = id;
        Versions = new ReadOnlyCollection<InstrumentVersion>(byRecording);
    }

    /// <summary>The instrument described.</summary>
    public InstrumentId Id { get; }

    /// <summary>Every version, in order of recording.</summary>
    public IReadOnlyList<InstrumentVersion> Versions { get; }

    /// <summary>When the latest version was recorded.</summary>
    public Timestamp LastRecordedAt
        => Versions[^1].RecordedAt;

    /// <summary>The instrument as described at <paramref name="at"/>; false when no known version describes that instant.</summary>
    public bool TryGetAt(PointInTime at, [NotNullWhen(true)] out Instrument? instrument)
    {
        // Versions are in order of recording: the last one that applies is the most recent knowledge.
        instrument = null;
        foreach (var version in Versions)
        {
            if (version.AppliesAt(at))
            {
                instrument = version.Instrument;
            }
        }

        return instrument is not null;
    }

    /// <summary>The history with <paramref name="version"/> appended: a change from a date, or a correction.</summary>
    /// <exception cref="ArgumentException">
    /// The version describes another instrument, is recorded before the latest version, or leaves a gap.
    /// </exception>
    public InstrumentHistory Record(InstrumentVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        if (version.RecordedAt < LastRecordedAt)
        {
            throw new ArgumentException(
                $"A version cannot be recorded before the latest one ({version.RecordedAt} < {LastRecordedAt}).", nameof(version));
        }

        return new InstrumentHistory([.. Versions, version]);
    }

    private static string? FindRecordingError(InstrumentVersion[] byRecording)
    {
        for (var index = 0; index < byRecording.Length; index++)
        {
            for (var other = index + 1; other < byRecording.Length; other++)
            {
                var first = byRecording[index];
                var second = byRecording[other];
                if (first.RecordedAt == second.RecordedAt && first.Validity.Overlaps(second.Validity))
                {
                    return $"Two versions recorded at {first.RecordedAt} describe overlapping periods "
                        + $"({first.Validity}, {second.Validity}).";
                }
            }
        }

        return null;
    }

    private static string? FindGap(InstrumentVersion[] byRecording)
    {
        // Checks the periods known after each recording instant cover a single period.
        for (var known = 1; known <= byRecording.Length; known++)
        {
            var isLastOfItsInstant = known == byRecording.Length
                || byRecording[known].RecordedAt != byRecording[known - 1].RecordedAt;
            if (!isLastOfItsInstant)
            {
                continue;
            }

            var periods = byRecording.Take(known).Select(version => version.Validity).OrderBy(period => period.From).ToArray();
            Timestamp? coveredUntil = periods[0].Until;
            for (var index = 1; index < periods.Length && coveredUntil is not null; index++)
            {
                var period = periods[index];
                if (period.From > coveredUntil)
                {
                    var knownAt = byRecording[known - 1].RecordedAt;
                    return $"Known at {knownAt}, the versions leave a gap from {coveredUntil} to {period.From}.";
                }

                if (period.Until is null || period.Until > coveredUntil)
                {
                    coveredUntil = period.Until;
                }
            }
        }

        return null;
    }
}
