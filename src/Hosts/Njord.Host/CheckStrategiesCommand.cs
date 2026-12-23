using System.Globalization;
using Njord.Strategies.Compilation;
using Njord.Strategies.Library;
using Njord.Strategies.Parameters;

namespace Njord.Host;

/// <summary>
/// <c>Njord.Host check-strategies [&lt;strategy&gt;…]</c>: compiles the strategies named, or all of them, and writes their
/// version, their parameters and what is wrong in their code, then stops; the Host itself does not start, and nothing is
/// traded. The arguments starting with <c>--</c> configure the Host as usual, e.g. <c>--Njord:Data:StrategiesFolder=…</c>.
/// </summary>
internal static class CheckStrategiesCommand
{
    public const string Name = "check-strategies";

    public const int Succeeded = 0;
    public const int Incorrect = 1;
    public const int Misused = 2;

    /// <summary>True when <paramref name="args"/> ask for this command rather than for the Host.</summary>
    public static bool IsAsked(string[] args)
        => args.Length > 0 && args[0] == Name;

    /// <summary>Runs the command.</summary>
    /// <returns><see cref="Succeeded"/>, <see cref="Incorrect"/> when a strategy cannot be used, or <see cref="Misused"/>.</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        var hostArguments = args.Skip(1).Where(argument => argument.StartsWith("--", StringComparison.Ordinal)).ToArray();
        var asked = args.Skip(1).Except(hostArguments).ToList();

        using var host = HostComposition.CreateBuilder(hostArguments).Build();
        var library = HostComposition.StrategiesOf(host);
        var known = library.ListNames();
        if (known.Count == 0)
        {
            await output.WriteLineAsync($"No strategy in {library.Location}: each one needs a folder there.").ConfigureAwait(false);
            return Misused;
        }

        var unknown = asked.Except(known).ToList();
        if (unknown.Count > 0)
        {
            await output.WriteLineAsync($"Unknown strategy: {string.Join(", ", unknown)}. In {library.Location}: {string.Join(", ", known)}.").ConfigureAwait(false);
            return Misused;
        }

        var areCorrect = true;
        foreach (var name in asked.Count == 0 ? known : asked)
        {
            areCorrect &= await CheckAsync(name, library, output, cancellationToken).ConfigureAwait(false);
        }

        return areCorrect ? Succeeded : Incorrect;
    }

    private static async Task<bool> CheckAsync(string name, StrategyLibrary library, TextWriter output, CancellationToken cancellationToken)
    {
        StrategyCode? code;
        try
        {
            code = library.Read(name);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            await output.WriteLineAsync($"{name}: cannot be read. {exception.Message}").ConfigureAwait(false);
            return false;
        }

        if (code is null)
        {
            await output.WriteLineAsync($"{name}: its folder was just deleted.").ConfigureAwait(false);
            return false;
        }

        var compilation = library.Compile(code, cancellationToken);
        using var strategies = compilation.Strategies;
        var state = strategies is null ? "cannot be used" : "correct";
        await output.WriteLineAsync($"{name}: {state}, version {code.Version}").ConfigureAwait(false);
        foreach (var problem in compilation.Problems)
        {
            await output.WriteLineAsync($"  {problem}").ConfigureAwait(false);
        }

        if (strategies is null)
        {
            return false;
        }

        await WriteDefinitionsAsync(strategies, output).ConfigureAwait(false);
        return true;
    }

    private static async Task WriteDefinitionsAsync(ILoadedStrategies strategies, TextWriter output)
    {
        foreach (var definition in strategies.Definitions)
        {
            await output.WriteLineAsync($"  {definition.Name}").ConfigureAwait(false);
            foreach (var parameter in definition.Parameters)
            {
                await output.WriteLineAsync($"    {Describe(parameter)}").ConfigureAwait(false);
            }
        }
    }

    /// <summary>For example <c>fast = 20, at least 1: Bars of the fast average.</c></summary>
    private static string Describe(StrategyParameter parameter)
    {
        var text = parameter.Name;
        if (parameter.IsRequired)
        {
            text += ", required";
        }
        else if (parameter.Default is not null)
        {
            text += $" = {parameter.Default}";
        }

        if (double.IsFinite(parameter.Minimum))
        {
            text += string.Create(CultureInfo.InvariantCulture, $", at least {parameter.Minimum}");
        }

        if (double.IsFinite(parameter.Maximum))
        {
            text += string.Create(CultureInfo.InvariantCulture, $", at most {parameter.Maximum}");
        }

        return parameter.Description is null ? text : $"{text}: {parameter.Description}";
    }
}
