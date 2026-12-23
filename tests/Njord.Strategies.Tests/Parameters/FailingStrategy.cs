namespace Njord.Strategies.Tests.Parameters;

/// <summary>Cannot even be created.</summary>
public sealed class FailingStrategy : Strategy
{
    public FailingStrategy()
        => throw new InvalidOperationException("No disk.");
}
