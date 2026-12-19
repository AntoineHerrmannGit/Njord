using System.Collections.ObjectModel;
using Njord.Domain.Instruments;
using Njord.Domain.Time;

namespace Njord.Domain.CorporateActions;

/// <summary>
/// Every corporate action recorded, append-only and bitemporal: the actions known at an instant are those recorded by
/// then, and when an action was recorded several times (a corrected dividend), the latest record known prevails.
/// </summary>
public sealed class CorporateActionHistory
{
    /// <summary>Creates a history from its records, in any order.</summary>
    public CorporateActionHistory(IReadOnlyList<CorporateAction> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        foreach (var record in records)
        {
            ArgumentNullException.ThrowIfNull(record, nameof(records));
        }

        Records = new ReadOnlyCollection<CorporateAction>([.. records.OrderBy(record => record.RecordedAt)]);
    }

    /// <summary>An empty history.</summary>
    public static CorporateActionHistory Empty { get; } = new([]);

    /// <summary>Every record, in order of recording.</summary>
    public IReadOnlyList<CorporateAction> Records { get; }

    /// <summary>The history with <paramref name="record"/> appended: a new action or a correction.</summary>
    /// <exception cref="ArgumentException">The record is dated before the latest one.</exception>
    public CorporateActionHistory Record(CorporateAction record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (Records.Count > 0 && record.RecordedAt < Records[^1].RecordedAt)
        {
            throw new ArgumentException(
                $"A record cannot be dated before the latest one ({record.RecordedAt} < {Records[^1].RecordedAt}).", nameof(record));
        }

        return new CorporateActionHistory([.. Records, record]);
    }

    /// <summary>
    /// The actions on <paramref name="instrument"/> known at <paramref name="knownAt"/>, each in its latest known
    /// version, by ex-date.
    /// </summary>
    public IReadOnlyList<CorporateAction> ActionsOn(InstrumentId instrument, Timestamp knownAt)
    {
        var latest = new List<CorporateAction>();
        foreach (var record in Records)
        {
            if (record.Instrument != instrument || record.RecordedAt > knownAt)
            {
                continue;
            }

            // Records are in order of recording: a later record of the same action replaces the earlier one.
            latest.RemoveAll(known => known.IsSameActionAs(record));
            latest.Add(record);
        }

        return [.. latest.OrderBy(action => action.ExDate)];
    }
}
