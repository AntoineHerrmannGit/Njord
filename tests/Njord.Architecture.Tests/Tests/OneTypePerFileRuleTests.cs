using Njord.Architecture.Tests.Rules;

namespace Njord.Architecture.Tests.Tests;

public sealed class OneTypePerFileRuleTests
{
    private readonly OneTypePerFileRule _rule = new();

    [Fact]
    public void Repository_files_declare_one_type_named_after_the_file()
        => SourceRuleAssert.RepositoryComplies(_rule);

    [Fact]
    public void File_declaring_two_types_is_reported()
    {
        // Given
        const string source = "namespace N; public sealed class Order { } public enum Side { Buy, Sell }";

        // When / Then
        Assert.Single(SourceRuleAssert.Violations(_rule, "src/Core/Njord.Domain/Order.cs", source));
    }

    [Fact]
    public void Type_not_matching_the_file_name_is_reported()
    {
        // When / Then
        Assert.Single(SourceRuleAssert.Violations(_rule, "src/Core/Njord.Domain/Fill.cs", "namespace N; public sealed class Order { }"));
    }

    [Fact]
    public void Partial_type_may_span_part_files()
    {
        // When / Then
        Assert.Empty(SourceRuleAssert.Violations(_rule, "src/Core/Njord.Domain/Order.Validation.cs", "namespace N; public sealed partial class Order { }"));
        Assert.Single(SourceRuleAssert.Violations(_rule, "src/Core/Njord.Domain/Order.Validation.cs", "namespace N; public sealed class Order { }"));
    }
}
