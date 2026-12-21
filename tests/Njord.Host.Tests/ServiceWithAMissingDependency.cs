namespace Njord.Host.Tests;

/// <summary>A service that depends on a service no project registers, to check that the container is validated.</summary>
internal sealed class ServiceWithAMissingDependency
{
    public ServiceWithAMissingDependency(IUnregisteredService unregistered)
    {
        Unregistered = unregistered;
    }

    public IUnregisteredService Unregistered { get; }
}
