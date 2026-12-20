namespace Njord.Serialization.Tests.Samples;

/// <summary>A type the generator cannot decompose: its constructor parameter matches no property.</summary>
public sealed class Ticker
{
    private readonly string _symbol;

    public Ticker(string symbol)
    {
        _symbol = symbol;
    }

    public override string ToString()
        => _symbol;

    public override bool Equals(object? obj)
        => obj is Ticker other && other._symbol == _symbol;

    public override int GetHashCode()
        => _symbol.GetHashCode(StringComparison.Ordinal);
}
