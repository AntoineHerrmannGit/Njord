namespace Njord.Architecture.Tests.Projects;

/// <summary>Architectural layers of the solution (docs/02-architecture.md §6.3).</summary>
public enum Layer
{
    Core,
    Business,
    ApplicationContracts,
    Technical,
    Presentation,
    Host,
    BuildTool,
}
