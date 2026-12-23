namespace Njord.Strategies.Compilation;

/// <summary>Something wrong in the code of a strategy, and where.</summary>
/// <param name="Severity">How serious it is.</param>
/// <param name="Code">Its code: that of the C# compiler, such as <c>CS0103</c>, or one of <see cref="CodeProblemCodes"/>.</param>
/// <param name="Message">What is wrong.</param>
/// <param name="Path">The file; empty when the problem is in none in particular.</param>
/// <param name="Line">The line, from 1; 0 without file.</param>
/// <param name="Column">The column, from 1; 0 without file.</param>
public sealed record CodeProblem(CodeProblemSeverity Severity, string Code, string Message, string Path, int Line, int Column)
{
    /// <summary>As compilers write it, e.g. <c>Trend.cs(12,5): error CS0103: …</c>.</summary>
    public override string ToString()
    {
        var severity = Severity == CodeProblemSeverity.Error ? "error" : "warning";
        var place = Path.Length == 0 ? "" : $"{Path}({Line},{Column}): ";
        return $"{place}{severity} {Code}: {Message}";
    }
}
