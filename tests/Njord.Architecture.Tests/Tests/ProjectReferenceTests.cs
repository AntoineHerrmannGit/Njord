using Njord.Architecture.Tests.Projects;
using Njord.Architecture.Tests.Rules;

namespace Njord.Architecture.Tests.Tests;

public sealed class ProjectReferenceTests
{
    [Fact]
    public void Solution_projects_reference_only_allowed_layers()
    {
        // Given
        var projects = SolutionProjectCatalog.All.ToDictionary(project => project.Name, StringComparer.Ordinal);

        // When
        var violations = projects.Values
            .SelectMany(source => source.ProjectReferences
                .Select(name => (source, target: projects[name]))
                .Select(pair => LayerDependencyRules.FindViolation(pair.source, pair.target) is { } reason
                    ? $"{pair.source.Name} -> {pair.target.Name}: {reason}"
                    : null))
            .OfType<string>()
            .ToList();

        // Then
        ViolationAssert.None(violations);
    }

    [Fact]
    public void Solution_projects_use_only_build_tools_as_analyzers()
    {
        // Given
        var projects = SolutionProjectCatalog.All.ToDictionary(project => project.Name, StringComparer.Ordinal);

        // When
        var violations = new List<string>();
        foreach (var source in projects.Values)
        {
            foreach (var name in source.AnalyzerReferences)
            {
                var reason = LayerDependencyRules.FindAnalyzerViolation(source, projects[name]);
                if (reason is not null)
                {
                    violations.Add($"{source.Name} -> {name}: {reason}");
                }
            }
        }

        // Then
        ViolationAssert.None(violations);
    }

    [Fact]
    public void Solution_projects_depend_at_build_time_only_on_the_plugins_their_host_ships()
    {
        // Given
        var projects = SolutionProjectCatalog.All.ToDictionary(project => project.Name, StringComparer.Ordinal);

        // When
        var violations = new List<string>();
        foreach (var source in projects.Values)
        {
            foreach (var name in source.BuildDependencies)
            {
                var reason = LayerDependencyRules.FindBuildDependencyViolation(source, projects[name]);
                if (reason is not null)
                {
                    violations.Add($"{source.Name} -> {name}: {reason}");
                }
            }
        }

        // Then
        ViolationAssert.None(violations);
    }

    [Fact]
    public void Only_a_host_ships_plugins_and_the_worker_and_nothing_else()
    {
        // Given
        var host = Project("Njord.Host", Layer.Host);
        var connector = Project("Njord.Connector.Vendor", Layer.Technical, isLoadedDynamically: true);

        // When / Then
        Assert.Null(LayerDependencyRules.FindBuildDependencyViolation(host, connector));
        Assert.Null(LayerDependencyRules.FindBuildDependencyViolation(host, Project("Njord.Worker", Layer.Host)));
        Assert.NotNull(LayerDependencyRules.FindViolation(host, Project("Njord.Worker", Layer.Host)));
        Assert.NotNull(LayerDependencyRules.FindBuildDependencyViolation(host, Project("Njord.Storage", Layer.Technical)));
        Assert.NotNull(LayerDependencyRules.FindBuildDependencyViolation(Project("Njord.Storage", Layer.Technical), connector));
    }

    [Fact]
    public void Build_tool_referenced_as_an_assembly_is_rejected()
    {
        // Given
        var contracts = Project("Njord.Contracts", Layer.ApplicationContracts);
        var generators = Project("Njord.Contracts.Generators", Layer.BuildTool);

        // When / Then
        Assert.NotNull(LayerDependencyRules.FindViolation(contracts, generators));
        Assert.Null(LayerDependencyRules.FindAnalyzerViolation(contracts, generators));
        Assert.NotNull(LayerDependencyRules.FindAnalyzerViolation(contracts, Project("Njord.Domain", Layer.Core)));
    }

    [Fact]
    public void Core_business_and_contract_projects_reference_only_the_abstractions_they_register_with()
    {
        // Given / When
        var violations = SolutionProjectCatalog.All
            .SelectMany(project => project.PackageReferences
                .Select(package => LayerDependencyRules.FindPackageViolation(project, package))
                .OfType<string>()
                .Select(violation => $"{project.Name}: {violation}"))
            .ToList();

        // Then
        ViolationAssert.None(violations);
    }

    [Fact]
    public void Business_module_referencing_a_technical_project_is_rejected()
    {
        // Given
        var data = Project("Njord.Data", Layer.Business);
        var storage = Project("Njord.Storage", Layer.Technical);

        // When
        var violation = LayerDependencyRules.FindViolation(data, storage);

        // Then
        Assert.NotNull(violation);
    }

    [Fact]
    public void Business_reference_missing_from_the_matrix_is_rejected()
    {
        // Given
        var pricing = Project("Njord.Pricing", Layer.Business);
        var risk = Project("Njord.Risk", Layer.Business);

        // When / Then
        Assert.NotNull(LayerDependencyRules.FindViolation(pricing, risk));
        Assert.Null(LayerDependencyRules.FindViolation(risk, pricing));
    }

    [Fact]
    public void Presentation_may_reference_only_pure_business_libraries()
    {
        // Given
        var charting = Project("Njord.Plugin.Charting", Layer.Presentation);

        // When / Then
        Assert.Null(LayerDependencyRules.FindViolation(charting, Project("Njord.Analytics", Layer.Business)));
        Assert.NotNull(LayerDependencyRules.FindViolation(charting, Project("Njord.Execution", Layer.Business)));
    }

    [Fact]
    public void Plugins_and_hosts_are_never_referenced()
    {
        // Given
        var host = Project("Njord.Host", Layer.Host);
        var connector = Project("Njord.Connector.Vendor", Layer.Technical, isLoadedDynamically: true);

        // When / Then
        Assert.NotNull(LayerDependencyRules.FindViolation(host, connector));
        Assert.NotNull(LayerDependencyRules.FindViolation(Project("Njord.Ui.Core", Layer.Presentation), host));
    }

    [Theory]
    [InlineData("Njord.Data", Layer.Business, "Microsoft.Extensions.DependencyInjection.Abstractions")]
    [InlineData("Njord.Data", Layer.Business, "Microsoft.Extensions.Options.ConfigurationExtensions")]
    [InlineData("Njord.Composition", Layer.ApplicationContracts, "Microsoft.Extensions.DependencyInjection.Abstractions")]
    [InlineData("Njord.Plugins.Abstractions", Layer.ApplicationContracts, "Microsoft.Extensions.Configuration.Abstractions")]
    [InlineData("Njord.Storage", Layer.Technical, "ParquetSharp")]
    public void Package_a_layer_registers_with_is_allowed(string name, Layer layer, string package)
    {
        // When / Then
        Assert.Null(LayerDependencyRules.FindPackageViolation(Project(name, layer), package));
    }

    [Theory]
    [InlineData("Njord.Domain", Layer.Core, "Microsoft.Extensions.DependencyInjection.Abstractions")]
    [InlineData("Njord.Data", Layer.Business, "ParquetSharp")]
    [InlineData("Njord.Data", Layer.Business, "Microsoft.Extensions.Hosting")]
    [InlineData("Njord.Contracts", Layer.ApplicationContracts, "Microsoft.Extensions.DependencyInjection.Abstractions")]
    [InlineData("Njord.Composition", Layer.ApplicationContracts, "Microsoft.Extensions.Configuration.Abstractions")]
    public void Package_beyond_the_registration_abstractions_is_rejected(string name, Layer layer, string package)
    {
        // When / Then
        Assert.NotNull(LayerDependencyRules.FindPackageViolation(Project(name, layer), package));
    }

    [Fact]
    public void Business_module_may_reference_the_composition_contract_only()
    {
        // Given
        var data = Project("Njord.Data", Layer.Business);

        // When / Then
        Assert.Null(LayerDependencyRules.FindViolation(data, Project("Njord.Composition", Layer.ApplicationContracts)));
        Assert.NotNull(LayerDependencyRules.FindViolation(data, Project("Njord.Contracts", Layer.ApplicationContracts)));
    }

    private static SolutionProject Project(string name, Layer layer, bool isLoadedDynamically = false)

        => new(name, layer, isLoadedDynamically, [], [], [], []);
}
