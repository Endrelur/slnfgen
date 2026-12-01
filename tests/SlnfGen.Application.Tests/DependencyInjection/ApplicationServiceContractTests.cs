using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Contracts.Generate;
using Xunit;

namespace SlnfGen.Application.Tests.DependencyInjection;

public sealed class ApplicationServiceContractTests
{
    [Fact]
    public void AddApplication_EveryServiceTypeIsDeclaredInContracts()
    {
        IServiceCollection services = ApplicationRegistrations.Create();

        services.Select(descriptor => descriptor.ServiceType.Assembly)
            .ShouldAllBe(assembly => assembly == typeof(IGenerateFiltersUseCase).Assembly);
    }
}
