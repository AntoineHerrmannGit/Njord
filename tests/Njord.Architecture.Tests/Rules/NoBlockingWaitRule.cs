using Microsoft.CodeAnalysis.CSharp.Syntax;
using Njord.Architecture.Tests.Sources;

namespace Njord.Architecture.Tests.Rules;

/// <summary>Never block on a task: no <c>.Wait()</c>, <c>Task.WaitAll</c> or <c>.GetAwaiter().GetResult()</c>.</summary>
internal sealed class NoBlockingWaitRule : ISourceRule
{
    public bool AppliesTo(SourceFile file)
        => true;

    public IEnumerable<string> Check(SourceFile file)

        => file.Root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Where(IsBlocking)
            .Select(invocation => $"{file.RelativePath}: blocking call {invocation}");

    private static bool IsBlocking(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return false;
        }

        return access.Name.Identifier.Text switch
        {
            "Wait" => invocation.ArgumentList.Arguments.Count == 0,
            "WaitAll" or "WaitAny" => access.Expression.ToString() is "Task" or "System.Threading.Tasks.Task",
            "GetResult" => access.Expression is InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "GetAwaiter" },
            },
            _ => false,
        };
    }
}
