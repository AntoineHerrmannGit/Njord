using Njord.Architecture.Tests.Rules;

namespace Njord.Architecture.Tests.Tests;

public sealed class NoServiceLocatorRuleTests
{
    private const string Resolution = "namespace N; public sealed class C { object M(System.IServiceProvider p) => p.GetRequiredService<object>(); }";
    private const string InjectedContainer = "namespace N; public sealed class C { public C(IServiceProvider services) { } }";
    private const string Activation = "namespace N; public sealed class C { object M(object p) => ActivatorUtilities.CreateInstance(p, typeof(C)); }";

    private readonly NoServiceLocatorRule _rule = new();

    [Fact]
    public void Production_code_outside_the_composition_never_touches_the_container()
        => SourceRuleAssert.RepositoryComplies(_rule);

    [Fact]
    public void Service_resolution_in_a_module_is_reported()
    {
        // When / Then
        Assert.NotEmpty(SourceRuleAssert.Violations(_rule, "src/Modules/Njord.Data/C.cs", Resolution));
    }

    [Fact]
    public void Service_of_a_host_that_is_not_its_composition_is_reported()
    {
        // When / Then
        Assert.NotEmpty(SourceRuleAssert.Violations(_rule, "src/Hosts/Njord.Host/LoadService.cs", Resolution));
        Assert.Single(SourceRuleAssert.Violations(_rule, "src/Hosts/Njord.Host/LoadService.cs", InjectedContainer));
        Assert.NotEmpty(SourceRuleAssert.Violations(_rule, "src/Hosts/Njord.Host/LoadService.cs", Activation));
    }

    [Theory]
    [InlineData("src/Hosts/Njord.Host/HostComposition.cs")]
    [InlineData("src/Modules/Njord.Data/DataServiceCollectionExtensions.cs")]
    [InlineData("src/Infrastructure/Njord.Bus/BusServiceCollectionExtensions.cs")]
    public void Composition_may_use_the_container(string path)
    {
        // When / Then
        Assert.Empty(SourceRuleAssert.Violations(_rule, path, Resolution));
        Assert.Empty(SourceRuleAssert.Violations(_rule, path, Activation));
    }

    [Fact]
    public void Composition_class_outside_a_host_is_not_composition()
    {
        // When / Then
        Assert.NotEmpty(SourceRuleAssert.Violations(_rule, "src/Modules/Njord.Data/DataComposition.cs", Resolution));
    }
}
