using Njord.Architecture.Tests.Rules;

namespace Njord.Architecture.Tests.Tests;

public sealed class NoNestedTypeRuleTests
{
    private readonly NoNestedTypeRule _rule = new();

    [Fact]
    public void Repository_declares_no_nested_type()
        => SourceRuleAssert.RepositoryComplies(_rule);

    [Fact]
    public void Nested_type_is_reported()
    {
        // Given
        const string source = "namespace N; public sealed class Order { private enum State { New } }";

        // When / Then
        Assert.Single(SourceRuleAssert.Violations(_rule, "src/Core/Njord.Domain/Order.cs", source));
    }
}
