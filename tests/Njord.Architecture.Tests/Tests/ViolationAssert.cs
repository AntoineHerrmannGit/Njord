namespace Njord.Architecture.Tests.Tests;

/// <summary>Fails with every violation on its own line, so the report is readable in full.</summary>
internal static class ViolationAssert
{
    public static void None(IReadOnlyCollection<string> violations)
        => Assert.True(violations.Count == 0, $"{violations.Count} violation(s):{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
}
