namespace Njord.Domain.Instruments;

/// <summary>Position of a tick table in the <see cref="TickTableSet"/> of a session.</summary>
/// <param name="Value">Index of the table, from 0.</param>
public readonly record struct TickTableId(int Value)
{
    /// <summary>Text such as <c>tick table #3</c>.</summary>
    public override string ToString()
        => $"tick table #{Value}";
}
