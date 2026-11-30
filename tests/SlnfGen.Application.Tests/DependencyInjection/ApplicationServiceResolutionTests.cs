using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Init;
using Xunit;

namespace SlnfGen.Application.Tests.DependencyInjection;

public sealed class ApplicationServiceResolutionTests
{
    [Fact]
    public void AddApplication_ProviderBuiltWithValidation_ResolvesEveryRegisteredService()
    {
        using ServiceProvider provider = ValidatedApplicationProvider.Build();

        provider.GetRequiredService<ISelectionResolver>().ShouldNotBeNull();
        provider.GetRequiredService<IFilterDiffer>().ShouldNotBeNull();
        provider.GetRequiredService<IGenerateFiltersUseCase>().ShouldNotBeNull();
        provider.GetRequiredService<IDoctorUseCase>().ShouldNotBeNull();
        provider.GetRequiredService<IInitConfigUseCase>().ShouldNotBeNull();
        provider.GetRequiredService<IEnumerable<IDoctorCheck>>().Count().ShouldBe(9);
    }
}
