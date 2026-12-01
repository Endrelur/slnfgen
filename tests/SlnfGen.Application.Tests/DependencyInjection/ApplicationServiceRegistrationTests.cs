using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Init;
using SlnfGen.Contracts.Update;
using Xunit;

namespace SlnfGen.Application.Tests.DependencyInjection;

public sealed class ApplicationServiceRegistrationTests
{
    [Fact]
    public void AddApplication_RegistersExactlyTheUseCaseAndLogicContracts()
    {
        IServiceCollection services = ApplicationRegistrations.Create();

        services.Select(descriptor => descriptor.ServiceType.Name).Order(StringComparer.Ordinal).ShouldBe(
        [
            nameof(IDoctorCheck),
            nameof(IDoctorCheck),
            nameof(IDoctorCheck),
            nameof(IDoctorCheck),
            nameof(IDoctorCheck),
            nameof(IDoctorCheck),
            nameof(IDoctorCheck),
            nameof(IDoctorCheck),
            nameof(IDoctorCheck),
            nameof(IDoctorUseCase),
            nameof(IFilterDiffer),
            nameof(IGenerateFiltersUseCase),
            nameof(IInitConfigUseCase),
            nameof(ISelectionResolver),
            nameof(IUpdateUseCase),
        ]);
    }

    [Fact]
    public void AddApplication_RegistersUseCasesAsTransientAndLogicAsSingleton()
    {
        IServiceCollection services = ApplicationRegistrations.Create();

        services.Single(descriptor => descriptor.ServiceType == typeof(IGenerateFiltersUseCase))
            .Lifetime.ShouldBe(ServiceLifetime.Transient);
        services.Single(descriptor => descriptor.ServiceType == typeof(IDoctorUseCase))
            .Lifetime.ShouldBe(ServiceLifetime.Transient);
        services.Single(descriptor => descriptor.ServiceType == typeof(IInitConfigUseCase))
            .Lifetime.ShouldBe(ServiceLifetime.Transient);
        services.Single(descriptor => descriptor.ServiceType == typeof(IUpdateUseCase))
            .Lifetime.ShouldBe(ServiceLifetime.Transient);
        services.Single(descriptor => descriptor.ServiceType == typeof(ISelectionResolver))
            .Lifetime.ShouldBe(ServiceLifetime.Singleton);
        services.Single(descriptor => descriptor.ServiceType == typeof(IFilterDiffer))
            .Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }
}
