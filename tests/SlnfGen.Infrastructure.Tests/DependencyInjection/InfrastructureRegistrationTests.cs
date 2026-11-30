using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Infrastructure.DependencyInjection;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.DependencyInjection;

/// <summary>
/// Checks which services the infrastructure registers, with which lifetime, and that each one is a contract.
/// </summary>
public sealed class InfrastructureRegistrationTests
{
    [Fact]
    public void AddInfrastructure_RegistersExactlyTheContractServices()
    {
        ServiceCollection services = new();

        services.AddInfrastructure();

        services.Select(descriptor => descriptor.ServiceType).ShouldBe(ContractServices.All, ignoreOrder: true);
    }

    [Fact]
    public void AddInfrastructure_EveryServiceTypeIsDeclaredInContracts()
    {
        ServiceCollection services = new();

        services.AddInfrastructure();

        services.Select(descriptor => descriptor.ServiceType.Assembly)
            .ShouldAllBe(assembly => assembly == typeof(IConfigLoader).Assembly);
    }

    [Fact]
    public void AddInfrastructure_RegistersEveryServiceAsSingleton()
    {
        ServiceCollection services = new();

        services.AddInfrastructure();

        services.Select(descriptor => descriptor.Lifetime).ShouldAllBe(lifetime => lifetime == ServiceLifetime.Singleton);
    }
}
