namespace Njord.Strategies;

/// <summary>Receives what a strategy writes for its user, dated by the clock of the session.</summary>
public interface IStrategyLog
{
    /// <summary>Keeps <paramref name="message"/>.</summary>
    void Write(StrategyLogLevel level, string message);
}
