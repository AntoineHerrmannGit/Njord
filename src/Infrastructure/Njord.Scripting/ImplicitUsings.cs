namespace Njord.Scripting;

/// <summary>The namespaces a strategy uses without having to name them.</summary>
internal static class ImplicitUsings
{
    /// <summary>The path of the file added to each compilation; no file of an author can have it.</summary>
    public const string Path = "<implicit usings>";

    private static readonly string[] _namespaces =
    [
        "System",
        "System.Collections.Generic",
        "System.IO",
        "System.Linq",
        "System.Net.Http",
        "System.Threading",
        "System.Threading.Tasks",
        "Njord.Analytics.Indicators",
        "Njord.Domain.CorporateActions",
        "Njord.Domain.Currencies",
        "Njord.Domain.Instruments",
        "Njord.Domain.MarketData",
        "Njord.Domain.Numerics",
        "Njord.Domain.Time",
        "Njord.Domain.Trading",
        "Njord.Strategies",
        "Njord.Strategies.Bricks",
        "Njord.Strategies.Bricks.Conditions",
        "Njord.Strategies.Bricks.Distances",
        "Njord.Strategies.Bricks.Measures",
        "Njord.Strategies.Bricks.Sizes",
        "Njord.Strategies.Parameters",
    ];

    /// <summary>The C# text of the file.</summary>
    public static string Text { get; } = string.Concat(_namespaces.Select(name => $"global using global::{name};\n"));
}
