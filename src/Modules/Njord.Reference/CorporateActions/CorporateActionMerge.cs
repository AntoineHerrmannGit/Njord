using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference.CorporateActions;

/// <summary>
/// Adds what a source answered to the book of an instrument: the actions it lacks, the corrections of those it has. An
/// action the source no longer lists is withdrawn only if it had not taken place when the source was last asked: a plan
/// with a shorter history never erases the past. Actions of other origins, such as those entered by hand, are untouched.
/// </summary>
internal sealed class CorporateActionMerge
{
    private readonly CorporateActionBook _book;
    private readonly DataSource _source;
    private readonly Timestamp _now;
    private readonly List<CorporateActionEntry> _entries;

    public CorporateActionMerge(CorporateActionBook book, DataSource source, Timestamp now)
    {
        _book = book;
        _source = source;
        _now = now;
        _entries = [.. book.Entries];
    }

    public int AddedCount { get; private set; }

    public int CorrectedCount { get; private set; }

    public int WithdrawnCount { get; private set; }

    /// <summary>The book with <paramref name="fetched"/>, everything the source lists now, merged.</summary>
    public CorporateActionBook Merge(IReadOnlyList<CorporateAction> fetched)
    {
        foreach (var action in fetched)
        {
            AddOrCorrect(action);
        }

        WithdrawCancelled(fetched);
        var checks = _book.Checks.Where(check => check.Source != _source).Append(new CorporateActionCheck(_source, _now)).ToList();
        return new CorporateActionBook(_book.Instrument, _entries, checks);
    }

    private void AddOrCorrect(CorporateAction action)
    {
        var known = _entries.LastOrDefault(entry => IsStanding(entry) && entry.Action.IsSameActionAs(action));
        if (known is not null && known.Action.HasSameTermsAs(action))
        {
            return;
        }

        _entries.Add(new CorporateActionEntry(action with { RecordedAt = _now }, _source, null));
        if (known is null)
        {
            AddedCount++;
        }
        else
        {
            CorrectedCount++;
        }
    }

    private void WithdrawCancelled(IReadOnlyList<CorporateAction> fetched)
    {
        var lastCheck = _book.LastCheckOf(_source);
        if (lastCheck is null)
        {
            return;
        }

        var lastCheckDay = DayRange.DayOf(lastCheck.Value);
        var cancelled = new List<CorporateAction>();
        for (var index = 0; index < _entries.Count; index++)
        {
            var entry = _entries[index];
            if (!IsStanding(entry) || entry.Action.ExDate < lastCheckDay || fetched.Any(entry.Action.IsSameActionAs))
            {
                continue;
            }

            _entries[index] = entry with { WithdrawnAt = _now };
            if (!cancelled.Any(entry.Action.IsSameActionAs))
            {
                cancelled.Add(entry.Action);
            }
        }

        WithdrawnCount = cancelled.Count;
    }

    private bool IsStanding(CorporateActionEntry entry)
        => entry.Origin == _source && entry.WithdrawnAt is null;
}
