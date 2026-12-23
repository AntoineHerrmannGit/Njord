namespace Njord.Strategies.Compilation;

/// <summary>How serious a problem of the code is.</summary>
public enum CodeProblemSeverity
{
    /// <summary>The strategy can run, but the author should look at it.</summary>
    Warning = 0,

    /// <summary>The strategy cannot run.</summary>
    Error = 1,
}
