using System.Globalization;
using Microsoft.CodeAnalysis;
using Njord.Strategies.Compilation;

namespace Njord.Scripting;

/// <summary>Writes the problems found by Roslyn, and those of Njord, as the authors of strategies read them.</summary>
internal static class CodeProblems
{
    /// <summary>An error at <paramref name="location"/>; without place when it is in no file.</summary>
    public static CodeProblem At(Location? location, string code, string message)
        => Create(location ?? Location.None, CodeProblemSeverity.Error, code, message);

    /// <summary>The problem of a diagnostic; its message is in English, as every message of Njord.</summary>
    public static CodeProblem Of(Diagnostic diagnostic)
    {
        var severity = diagnostic.Severity == DiagnosticSeverity.Error ? CodeProblemSeverity.Error : CodeProblemSeverity.Warning;
        return Create(diagnostic.Location, severity, diagnostic.Id, diagnostic.GetMessage(CultureInfo.InvariantCulture));
    }

    /// <summary>The same problems in the order of the files, then of the lines.</summary>
    public static IReadOnlyList<CodeProblem> Sort(IEnumerable<CodeProblem> problems)
        => problems
            .OrderBy(problem => problem.Path, StringComparer.Ordinal)
            .ThenBy(problem => problem.Line)
            .ThenBy(problem => problem.Column)
            .ToList();

    private static CodeProblem Create(Location location, CodeProblemSeverity severity, string code, string message)
    {
        if (!location.IsInSource)
        {
            return new CodeProblem(severity, code, message, Path: "", Line: 0, Column: 0);
        }

        // Roslyn counts from 0.
        var start = location.GetLineSpan().StartLinePosition;
        return new CodeProblem(severity, code, message, location.SourceTree.FilePath, start.Line + 1, start.Character + 1);
    }
}
