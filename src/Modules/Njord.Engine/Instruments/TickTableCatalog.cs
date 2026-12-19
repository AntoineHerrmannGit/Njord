using Njord.Domain.Instruments;

namespace Njord.Engine.Instruments;

/// <summary>
/// Collects the tick tables of a session while its instruments are compiled: equal tables get the same
/// <see cref="TickTableId"/>, so a table shared by many instruments is stored once in the <see cref="TickTableSet"/>.
/// </summary>
public sealed class TickTableCatalog
{
    private readonly Dictionary<TickTable, TickTableId> _ids = [];
    private readonly List<TickTable> _tables = [];

    /// <summary>The identifier of <paramref name="table"/>, registering it when it is new.</summary>
    public TickTableId Register(TickTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (_ids.TryGetValue(table, out var id))
        {
            return id;
        }

        id = new TickTableId(_tables.Count);
        _ids.Add(table, id);
        _tables.Add(table);
        return id;
    }

    /// <summary>The hot-path set of the registered tables.</summary>
    public TickTableSet Build()
        => new(_tables);
}
