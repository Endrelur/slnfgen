using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Application.DependencyInjection;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using Xunit;

namespace SlnfGen.Application.Tests.DependencyInjection;

public sealed class ApplicationServiceRegistrationTests
{
    [Fact]
    public void AddApplication_RegistersExactlyTheUseCaseAndLogicContracts()
    {
        var services = new ServiceCollection();

        services.AddApplication();

        services.Select(descriptor => descriptor.ServiceType.Name).Order(StringComparer.Ordinal).ShouldBe(
        [
            nameof(IFilterDiffer),
            nameof(IGenerateFiltersUseCase),
            nameof(ISelectionResolver),
        ]);
    }

    [Fact]
    public void AddApplication_RegistersUseCaseAsTransientAndLogicAsSingleton()
    {
        var services = new ServiceCollection();

        services.AddApplication();

        services.Single(descriptor => descriptor.ServiceType == typeof(IGenerateFiltersUseCase))
            .Lifetime.ShouldBe(ServiceLifetime.Transient);
        services.Single(descriptor => descriptor.ServiceType == typeof(ISelectionResolver))
            .Lifetime.ShouldBe(ServiceLifetime.Singleton);
        services.Single(descriptor => descriptor.ServiceType == typeof(IFilterDiffer))
            .Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }

    [Fact]
    public void AddApplication_EveryServiceTypeIsDeclaredInContracts()
    {
        var services = new ServiceCollection();

        services.AddApplication();

        services.Select(descriptor => descriptor.ServiceType.Assembly)
            .ShouldAllBe(assembly => assembly == typeof(IGenerateFiltersUseCase).Assembly);
    }
}
