namespace Njord.Strategies.Compilation;

/// <summary>The codes of the problems Njord finds itself, beside those of the C# compiler.</summary>
public static class CodeProblemCodes
{
    /// <summary>The code reads the clock of the system.</summary>
    public const string SystemClock = "NJ0001";

    /// <summary>A class of strategy is wrong: its constructor, its parameters.</summary>
    public const string WrongStrategy = "NJ0002";

    /// <summary>There is no strategy in the files.</summary>
    public const string NoStrategy = "NJ0003";

    /// <summary>Two strategies have the same name.</summary>
    public const string SameName = "NJ0004";
}
