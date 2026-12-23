namespace Njord.Strategies.Compilation;

/// <summary>A C# file of a strategy.</summary>
/// <param name="Path">Its path, as problems and failures name it, e.g. <c>Trend/Trend.cs</c>.</param>
/// <param name="Text">Its content.</param>
public sealed record StrategySource(string Path, string Text);
