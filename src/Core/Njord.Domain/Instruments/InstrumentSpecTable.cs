namespace Njord.Domain.Instruments;

/// <summary>
/// The specs of the tradable instruments of a session, for the hot path. Finding a spec takes two array reads: the
/// instrument identifier indexes a slot array, and the slot indexes a dense spec array. Slots run from 0 to
/// <see cref="Count"/> − 1, so other per-instrument state of the pipeline (books, positions) can use the same slots.
/// Immutable for the session: no lock, no allocation, no exception on lookup.
/// </summary>
public sealed class InstrumentSpecTable
{
    private readonly int[] _slotPlusOneById;
    private readonly InstrumentSpec[] _specs;

    /// <summary>Builds the table.</summary>
    /// <exception cref="ArgumentException">An identifier is not assigned, or is there twice.</exception>
    public InstrumentSpecTable(IReadOnlyList<InstrumentSpec> specs)
    {
        ArgumentNullException.ThrowIfNull(specs);
        if (specs.Any(spec => !spec.Id.IsAssigned) || specs.DistinctBy(spec => spec.Id).Count() != specs.Count)
        {
            throw new ArgumentException("The instruments of a session have assigned and distinct identifiers.", nameof(specs));
        }

        _specs = [.. specs];
        var maxId = _specs.Length == 0 ? 0 : _specs.Max(spec => spec.Id.Value);
        _slotPlusOneById = new int[maxId + 1];
        for (var slot = 0; slot < _specs.Length; slot++)
        {
            _slotPlusOneById[_specs[slot].Id.Value] = slot + 1;
        }
    }

    /// <summary>A table without instruments.</summary>
    public static InstrumentSpecTable Empty { get; } = new([]);

    /// <summary>Number of tradable instruments.</summary>
    public int Count
        => _specs.Length;

    /// <summary>The spec at <paramref name="slot"/>, by reference, without copy.</summary>
    /// <exception cref="IndexOutOfRangeException"><paramref name="slot"/> is not a slot of the table: a bug.</exception>
    public ref readonly InstrumentSpec this[int slot]
        => ref _specs[slot];

    /// <summary>Finds the slot of <paramref name="id"/>; false when the instrument is not tradable in this session.</summary>
    public bool TryGetSlot(InstrumentId id, out int slot)
    {
        var value = id.Value;
        slot = (uint)value < (uint)_slotPlusOneById.Length ? _slotPlusOneById[value] - 1 : -1;
        return slot >= 0;
    }
}
