using Njord.Domain.MarketData;

namespace Njord.Host;

/// <summary>
/// The arguments of a command on the reference, <c>&lt;command&gt; [--source &lt;source&gt;] &lt;symbol&gt;…</c>; the other
/// arguments starting with <c>--</c> configure the Host as usual, e.g. <c>--Njord:Data:Folder=…</c>.
/// </summary>
/// <param name="Source">The source named; null when it was left out.</param>
/// <param name="Requests">The symbols or families.</param>
/// <param name="HostArguments">The arguments of the Host.</param>
internal sealed record ReferenceCommandArguments(string? Source, IReadOnlyList<string> Requests, string[] HostArguments)
{
    private const string SourceOption = "--source";

    /// <summary>Reads <paramref name="args"/>, the name of the command first; returns null and why when they are misused.</summary>
    public static ReferenceCommandArguments? TryRead(string[] args, string examples, out string? misuse)
    {
        ArgumentNullException.ThrowIfNull(args);
        misuse = null;
        string? source = null;
        var requests = new List<string>();
        var hostArguments = new List<string>();
        for (var index = 1; index < args.Length; index++)
        {
            if (args[index] == SourceOption)
            {
                index++;
                if (index >= args.Length || !DataSource.IsValidName(args[index]))
                {
                    misuse = $"{SourceOption} needs the name of a source, such as MASSIVE.";
                    return null;
                }

                source = args[index];
            }
            else if (args[index].StartsWith("--", StringComparison.Ordinal))
            {
                hostArguments.Add(args[index]);
            }
            else
            {
                requests.Add(args[index]);
            }
        }

        if (requests.Count == 0)
        {
            misuse = $"Usage: Njord.Host {args[0]} [{SourceOption} <source>] {examples}";
            return null;
        }

        return new ReferenceCommandArguments(source, requests, [.. hostArguments]);
    }
}
