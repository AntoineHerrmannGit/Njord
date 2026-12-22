using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference.CorporateActions;

/// <summary>
/// The corporate actions of one instrument, append-only, whatever their origin, and when each source was last asked.
/// </summary>
public sealed record CorporateActionBook
{
    /// <summary>Creates a book.</summary>
    /// <exception cref="ArgumentException">An action is about another instrument.</exception>
    public CorporateActionBook(InstrumentId instrument, IReadOnlyList<CorporateActionEntry> entries, IReadOnlyList<CorporateActionCheck> checks)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(checks);
        var stranger = entries.FirstOrDefault(entry => entry.Action.Instrument != instrument);
        if (stranger is not null)
        {
            throw new ArgumentException($"{stranger.Action} is not about {instrument}.", nameof(entries));
        }

        Instrument = instrument;
        Entries = entries;
        Checks = checks;
    }

    /// <summary>The instrument.</summary>
    public InstrumentId Instrument { get; }

    /// <summary>Every record, corrections and withdrawn actions included.</summary>
    public IReadOnlyList<CorporateActionEntry> Entries { get; }

    /// <summary>When each source last answered.</summary>
    public IReadOnlyList<CorporateActionCheck> Checks { get; }

    /// <summary>The book of an instrument nothing is known about.</summary>
    public static CorporateActionBook Empty(InstrumentId instrument)
        => new(instrument, [], []);

    /// <summary>When <paramref name="source"/> last answered; null if never.</summary>
    public Timestamp? LastCheckOf(DataSource source)
        => Checks.FirstOrDefault(check => check.Source == source)?.At;

    /// <summary>The actions that stood at <paramref name="time"/>, each in its latest version then, by ex-date.</summary>
    public IReadOnlyList<CorporateAction> ActionsKnownAt(Timestamp time)
    {
        var known = Entries.Where(entry => entry.IsKnownAt(time)).Select(entry => entry.Action).ToList();
        return new CorporateActionHistory(known).ActionsOn(Instrument, time);
    }
}
