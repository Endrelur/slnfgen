using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Infrastructure.DependencyInjection;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.DependencyInjection;

/// <summary>
/// Checks that the container builds every registered infrastructure service with validation on, so that a missing
/// dependency fails at startup rather than at the first command.
/// </summary>
public sealed class InfrastructureContainerTests
{
    [Fact]
    public void AddInfrastructure_ContainerResolvesEveryServiceWithValidationOn()
    {
        ServiceCollection services = new();
        services.AddInfrastructure();
        ServiceProviderOptions options = new()
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        };

        using ServiceProvider provider = services.BuildServiceProvider(options);

        foreach (Type serviceType in ContractServices.All)
        {
            provider.GetRequiredService(serviceType).ShouldNotBeNull(serviceType.Name);
        }
    }
}
