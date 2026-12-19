using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;

namespace Njord.Domain.Instruments;

/// <summary>
/// The bitemporal histories of a set of instruments, one per instrument: gives the reference data at a
/// <see cref="PointInTime"/>, e.g. to build the tradable universe of a backtest day with the characteristics of that
/// day, as known today or as known when the backtest first ran.
/// </summary>
public sealed class ReferenceHistory
{
    private readonly Dictionary<InstrumentId, InstrumentHistory> _byId;

    /// <summary>Creates the set of histories.</summary>
    /// <exception cref="ArgumentException">Two histories describe the same instrument.</exception>
    public ReferenceHistory(IReadOnlyList<InstrumentHistory> histories)
    {
        ArgumentNullException.ThrowIfNull(histories);
        _byId = [];
        foreach (var history in histories)
        {
            ArgumentNullException.ThrowIfNull(history, nameof(histories));
            if (!_byId.TryAdd(history.Id, history))
            {
                throw new ArgumentException($"Two histories describe the instrument {history.Id}.", nameof(histories));
            }
        }

        Histories = new ReadOnlyCollection<InstrumentHistory>([.. histories]);
    }

    /// <summary>The histories, in the order given.</summary>
    public IReadOnlyList<InstrumentHistory> Histories { get; }

    /// <summary>The history of <paramref name="id"/>; false when the instrument is unknown.</summary>
    public bool TryGetHistory(InstrumentId id, [NotNullWhen(true)] out InstrumentHistory? history)
        => _byId.TryGetValue(id, out history);

    /// <summary>
    /// The instruments described at <paramref name="at"/>, in the order of the histories; an instrument not yet known,
    /// or whose known versions do not cover the instant, is left out.
    /// </summary>
    public IReadOnlyList<Instrument> InstrumentsAt(PointInTime at)
    {
        var instruments = new List<Instrument>();
        foreach (var history in Histories)
        {
            if (history.TryGetAt(at, out var instrument))
            {
                instruments.Add(instrument);
            }
        }

        return instruments;
    }
}
