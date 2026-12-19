using Njord.Architecture.Tests.Rules;

namespace Njord.Architecture.Tests.Tests;

public sealed class BusinessRegionRuleTests
{
    private readonly BusinessRegionRule _rule = new();

    [Fact]
    public void Repository_regions_are_named_after_business_capabilities()
        => SourceRuleAssert.RepositoryComplies(_rule);

    [Fact]
    public void Business_region_is_accepted()
    {
        // Given
        const string source = "namespace N; public sealed class C {\n#region Order validation\n#endregion\n}";

        // When / Then
        Assert.Empty(SourceRuleAssert.Violations(_rule, "src/Modules/Njord.Risk/C.cs", source));
    }

    [Theory]
    [InlineData("Fields")]
    [InlineData("private methods")]
    [InlineData("")]
    public void Technical_region_is_reported(string name)
    {
        // Given
        var source = $"namespace N; public sealed class C {{\n#region {name}\n#endregion\n}}";

        // When / Then
        Assert.Single(SourceRuleAssert.Violations(_rule, "src/Modules/Njord.Risk/C.cs", source));
    }

    [Fact]
    public void Nested_region_is_reported()
    {
        // Given
        const string source = "namespace N; public sealed class C {\n#region Order validation\n#region Size check\n#endregion\n#endregion\n}";

        // When / Then
        Assert.Single(SourceRuleAssert.Violations(_rule, "src/Modules/Njord.Risk/C.cs", source));
    }
}
