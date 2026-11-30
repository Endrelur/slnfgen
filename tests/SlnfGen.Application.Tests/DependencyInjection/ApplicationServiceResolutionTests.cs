using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using SlnfGen.Application.DependencyInjection;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using Xunit;

namespace SlnfGen.Application.Tests.DependencyInjection;

public sealed class ApplicationServiceResolutionTests
{
    [Fact]
    public void AddApplication_ProviderBuiltWithValidation_ResolvesEveryRegisteredService()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        services.AddSingleton(Substitute.For<IConfigLoader>());
        services.AddSingleton(Substitute.For<ISolutionReader>());
        services.AddSingleton(Substitute.For<IProjectReferenceReader>());
        services.AddSingleton(Substitute.For<IFilterStore>());
        services.AddSingleton(Substitute.For<IProgressReporter>());
        var options = new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true };
        using ServiceProvider provider = services.BuildServiceProvider(options);

        provider.GetRequiredService<ISelectionResolver>().ShouldNotBeNull();
        provider.GetRequiredService<IFilterDiffer>().ShouldNotBeNull();
        provider.GetRequiredService<IGenerateFiltersUseCase>().ShouldNotBeNull();
    }
}
