using Njord.Architecture.Tests.Rules;

namespace Njord.Architecture.Tests.Tests;

public sealed class NoSystemClockRuleTests
{
    private const string Source = "namespace N; public sealed class C { public System.DateTime T() => DateTime.UtcNow; }";

    private readonly NoSystemClockRule _rule = new();

    [Fact]
    public void Core_and_business_code_never_reads_the_system_clock()
        => SourceRuleAssert.RepositoryComplies(_rule);

    [Fact]
    public void System_clock_in_business_code_is_reported()
    {
        // When / Then
        Assert.Single(SourceRuleAssert.Violations(_rule, "src/Modules/Njord.Risk/C.cs", Source));
    }

    [Fact]
    public void System_clock_in_technical_code_is_allowed()
    {
        // When / Then
        Assert.Empty(SourceRuleAssert.Violations(_rule, "src/Infrastructure/Njord.Platform/C.cs", Source));
    }
}
