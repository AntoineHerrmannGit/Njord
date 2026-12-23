using Njord.Strategies.Parameters;

namespace Njord.Strategies.Tests.Parameters;

/// <summary>Every mistake an author can make in the declaration of a parameter.</summary>
public sealed class WrongDeclarationStrategy : Strategy
{
    public required int Forgotten { get; init; }

    [Parameter]
    public int ReadOnly { get; }

    [Parameter]
    public DateTime Date { get; init; }

    [Parameter(Minimum = 1)]
    public string Text { get; init; } = "";

    [Parameter(Minimum = 2, Maximum = 1)]
    public int Reversed { get; init; }

    [Parameter(Minimum = 5)]
    public int LowDefault { get; init; } = 4;

    [Parameter]
    internal int Hidden { get; init; }
}
