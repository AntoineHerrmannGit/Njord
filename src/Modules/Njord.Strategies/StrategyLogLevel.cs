namespace Njord.Strategies;

/// <summary>How much a message of a strategy matters.</summary>
public enum StrategyLogLevel
{
    /// <summary>What the strategy does and why.</summary>
    Information = 1,

    /// <summary>Something the user should look at.</summary>
    Warning = 2,
}
