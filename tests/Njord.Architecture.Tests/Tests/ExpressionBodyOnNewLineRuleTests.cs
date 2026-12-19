using Njord.Architecture.Tests.Rules;

namespace Njord.Architecture.Tests.Tests;

public sealed class ExpressionBodyOnNewLineRuleTests
{
    private const string Path = "src/Core/Njord.Domain/C.cs";

    private readonly ExpressionBodyOnNewLineRule _rule = new();

    [Fact]
    public void Repository_expression_bodies_start_on_a_new_line()
        => SourceRuleAssert.RepositoryComplies(_rule);

    [Theory]
    [InlineData("public int Size => 1;")]
    [InlineData("public int Twice(int value) => value * 2;")]
    [InlineData("public int Size { get => 1; }")]
    [InlineData("public C() => Count();")]
    public void Expression_body_on_the_declaration_line_is_reported(string member)
    {
        // Given
        var source = $"namespace N; public sealed class C {{ {member} private static int Count() {{ return 0; }} }}";

        // When / Then
        Assert.Single(SourceRuleAssert.Violations(_rule, Path, source));
    }

    [Fact]
    public void Expression_body_on_a_new_line_is_accepted()
    {
        // Given
        const string source = "namespace N; public sealed class C {\n public int Twice(int value)\n  => value * 2;\n"
            + " public int Size\n {\n  get\n   => 1;\n }\n}";

        // When / Then
        Assert.Empty(SourceRuleAssert.Violations(_rule, Path, source));
    }

    [Fact]
    public void Lambdas_and_switch_arms_are_not_checked()
    {
        // Given
        const string source = "namespace N; public sealed class C {\n public int M(int[] values)\n {\n"
            + "  var name = values.Length switch { 0 => \"none\", _ => \"some\" };\n  return values.Count(v => v > 0);\n }\n}";

        // When / Then
        Assert.Empty(SourceRuleAssert.Violations(_rule, Path, source));
    }
}
