using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Njord.Serialization.Generators.Tests;

/// <summary>Runs the generator on a source and compiles the result.</summary>
internal sealed class GeneratorRun
{
    private GeneratorRun(ImmutableArray<Diagnostic> generatorDiagnostics, ImmutableArray<Diagnostic> compilationErrors, IReadOnlyList<string> generatedFiles)
    {
        GeneratorDiagnostics = generatorDiagnostics;
        CompilationErrors = compilationErrors;
        GeneratedFiles = generatedFiles;
    }

    /// <summary>Diagnostics reported by the generator.</summary>
    public ImmutableArray<Diagnostic> GeneratorDiagnostics { get; }

    /// <summary>Compilation errors of the source and the generated code together.</summary>
    public ImmutableArray<Diagnostic> CompilationErrors { get; }

    /// <summary>Hint names of the generated files.</summary>
    public IReadOnlyList<string> GeneratedFiles { get; }

    public IReadOnlyList<string> GeneratorDiagnosticIds
        => GeneratorDiagnostics.Select(diagnostic => diagnostic.Id).ToList();

    public static GeneratorRun Of(string source)
    {
        var platform = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        var references = platform.Split(Path.PathSeparator)
            .Append(typeof(BusWriter).Assembly.Location)
            .Select(path => MetadataReference.CreateFromFile(path));
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);
        var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);
        var compilation = CSharpCompilation.Create(
            "Samples",
            [CSharpSyntaxTree.ParseText(source, parseOptions)],
            references,
            options);

        var driver = CSharpGeneratorDriver.Create([new BusMessageGenerator().AsSourceGenerator()], parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        var errors = output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToImmutableArray();
        var files = driver.GetRunResult().GeneratedTrees.Select(tree => Path.GetFileName(tree.FilePath)).ToList();
        return new GeneratorRun(diagnostics, errors, files);
    }
}
