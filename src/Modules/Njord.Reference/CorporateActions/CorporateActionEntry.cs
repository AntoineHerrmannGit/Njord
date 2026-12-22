using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference.CorporateActions;

/// <summary>
/// A corporate action as Njord recorded it. A correction is another entry, recorded later; an action cancelled before
/// it took place is withdrawn, and still known for readings as of an earlier time.
/// </summary>
/// <param name="Action">The action.</param>
/// <param name="Origin">Who told it: a source such as <c>MASSIVE</c>, or <see cref="Manual"/>.</param>
/// <param name="WithdrawnAt">When Njord learnt that it was cancelled; null while it stands.</param>
public sealed record CorporateActionEntry(CorporateAction Action, DataSource Origin, Timestamp? WithdrawnAt)
{
    /// <summary>The origin of the actions entered by hand, such as spin-offs; no update touches them.</summary>
    public static DataSource Manual { get; } = new("MANUAL");

    /// <summary>True when the action was recorded, and not withdrawn, at <paramref name="time"/>.</summary>
    public bool IsKnownAt(Timestamp time)
        => Action.RecordedAt <= time && (WithdrawnAt is null || time < WithdrawnAt);
}
