using Njord.Architecture.Tests.Rules;

namespace Njord.Architecture.Tests.Tests;

public sealed class NoServiceLocatorRuleTests
{
    private const string Source = "namespace N; public sealed class C { object M(System.IServiceProvider p) => p.GetRequiredService<object>(); }";

    private readonly NoServiceLocatorRule _rule = new();

    [Fact]
    public void Production_code_outside_hosts_never_resolves_services()
        => SourceRuleAssert.RepositoryComplies(_rule);

    [Fact]
    public void Service_resolution_in_a_module_is_reported()
    {
        // When / Then
        Assert.Single(SourceRuleAssert.Violations(_rule, "src/Modules/Njord.Data/C.cs", Source));
    }

    [Fact]
    public void Service_resolution_in_a_host_is_allowed()
    {
        // When / Then
        Assert.Empty(SourceRuleAssert.Violations(_rule, "src/Hosts/Njord.Host/C.cs", Source));
    }
}
