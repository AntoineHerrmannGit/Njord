using Microsoft.CodeAnalysis.CSharp.Syntax;
using Njord.Architecture.Tests.Sources;

namespace Njord.Architecture.Tests.Rules;

/// <summary>Core and business code reads time from the injected clock, never from the system (ADR-010).</summary>
internal sealed class NoSystemClockRule : ISourceRule
{
    private static readonly HashSet<string> _clockTypes = ["DateTime", "DateTimeOffset", "System.DateTime", "System.DateTimeOffset"];
    private static readonly HashSet<string> _clockMembers = ["Now", "UtcNow", "Today"];

    public bool AppliesTo(SourceFile file)
        => file.IsCoreOrBusiness;

    public IEnumerable<string> Check(SourceFile file)

        => file.Root.DescendantNodes()
            .OfType<MemberAccessExpressionSyntax>()
            .Where(access => _clockMembers.Contains(access.Name.Identifier.Text)
                && _clockTypes.Contains(access.Expression.ToString()))
            .Select(access => $"{file.RelativePath}: {access} (use IClock)");
}
