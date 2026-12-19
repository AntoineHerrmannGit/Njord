using Njord.Architecture.Tests.Rules;

namespace Njord.Architecture.Tests.Tests;

public sealed class NoBlockingWaitRuleTests
{
    private readonly NoBlockingWaitRule _rule = new();

    [Fact]
    public void Repository_never_blocks_on_a_task()
        => SourceRuleAssert.RepositoryComplies(_rule);

    [Theory]
    [InlineData("task.Wait();")]
    [InlineData("task.GetAwaiter().GetResult();")]
    [InlineData("Task.WaitAll(task);")]
    public void Blocking_call_is_reported(string statement)
    {
        // Given
        var source = $"namespace N; public sealed class C {{ void M(System.Threading.Tasks.Task task) {{ {statement} }} }}";

        // When / Then
        Assert.Single(SourceRuleAssert.Violations(_rule, "src/Modules/Njord.Data/C.cs", source));
    }

    [Fact]
    public void Awaited_task_is_accepted()
    {
        // Given
        const string source = "namespace N; public sealed class C { async System.Threading.Tasks.Task M(System.Threading.Tasks.Task task) { await task; } }";

        // When / Then
        Assert.Empty(SourceRuleAssert.Violations(_rule, "src/Modules/Njord.Data/C.cs", source));
    }
}
