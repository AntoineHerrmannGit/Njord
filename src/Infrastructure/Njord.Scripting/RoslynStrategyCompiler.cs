using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Njord.Strategies.Compilation;

namespace Njord.Scripting;

/// <summary>Compiles strategies with Roslyn, in memory: nothing is written on the disk.</summary>
internal sealed class RoslynStrategyCompiler : IStrategyCompiler
{
    /// <summary>
    /// The version of C# of .NET 10. Fixed, so that a new version of Roslyn does not change what a strategy means.
    /// </summary>
    private static readonly CSharpParseOptions _language = new(LanguageVersion.CSharp14);

    private static readonly CSharpCompilationOptions _options = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Release,
        nullableContextOptions: NullableContextOptions.Enable,
        deterministic: true);

    private readonly Lazy<IReadOnlyList<MetadataReference>> _references = new(StrategyReferences.Find);

    public StrategyCompilation Compile(string name, IReadOnlyList<StrategySource> sources, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(sources);
        var samePath = sources.GroupBy(source => source.Path, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1);
        if (samePath is not null)
        {
            throw new ArgumentException($"Two files have the path {samePath.Key}.", nameof(sources));
        }

        var compilation = Parse(name, sources, cancellationToken);
        var problems = compilation.GetDiagnostics(cancellationToken)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning && !diagnostic.IsSuppressed)
            .Select(CodeProblems.Of)
            .Concat(SystemClockFinder.Find(compilation, cancellationToken))
            .ToList();
        var strategies = HasError(problems) ? null : Load(name, compilation, problems, cancellationToken);
        return new StrategyCompilation(strategies, CodeProblems.Sort(problems));
    }

    private CSharpCompilation Parse(string name, IReadOnlyList<StrategySource> sources, CancellationToken cancellationToken)
    {
        var trees = sources
            .Append(new StrategySource(ImplicitUsings.Path, ImplicitUsings.Text))
            .Select(source => CSharpSyntaxTree.ParseText(SourceText.From(source.Text, Encoding.UTF8), _language, source.Path, cancellationToken));
        return CSharpCompilation.Create($"Strategies.{name}", trees, _references.Value, _options);
    }

    /// <summary>Loads the result and reads its strategies; adds what is wrong to <paramref name="problems"/>.</summary>
    private static LoadedStrategies? Load(string name, CSharpCompilation compilation, List<CodeProblem> problems, CancellationToken cancellationToken)
    {
        using var code = new MemoryStream();

        // With the symbols, a failure of a strategy tells its file and its line.
        using var symbols = new MemoryStream();
        var emitted = compilation.Emit(code, symbols, cancellationToken: cancellationToken);
        if (!emitted.Success)
        {
            problems.AddRange(emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(CodeProblems.Of));
            return null;
        }

        code.Position = 0;
        symbols.Position = 0;
        var context = new StrategyLoadContext(name);
        var finder = new StrategyFinder(compilation);
        var definitions = finder.Find(context.LoadFromStream(code, symbols));
        problems.AddRange(finder.Problems);
        if (HasError(finder.Problems))
        {
            context.Unload();
            return null;
        }

        return new LoadedStrategies(context, definitions);
    }

    private static bool HasError(IEnumerable<CodeProblem> problems)
        => problems.Any(problem => problem.Severity == CodeProblemSeverity.Error);
}
