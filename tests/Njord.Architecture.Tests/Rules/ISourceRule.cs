using Njord.Architecture.Tests.Sources;

namespace Njord.Architecture.Tests.Rules;

/// <summary>A coding rule checked on the syntax of a source file.</summary>
internal interface ISourceRule
{
    /// <summary>True when the rule applies to the file.</summary>
    bool AppliesTo(SourceFile file);

    /// <summary>Describes every violation of the rule found in the file.</summary>
    IEnumerable<string> Check(SourceFile file);
}
