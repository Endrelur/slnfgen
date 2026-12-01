using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SlnfGen.Application.DependencyInjection;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Environment;
using SlnfGen.Contracts.FileSystem;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Install;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Releases;
using SlnfGen.Contracts.Solutions;

namespace SlnfGen.Application.Tests.DependencyInjection;

/// <summary>
/// Builds a service provider with the application registered and every adapter it needs replaced by a substitute, with
/// scope and build validation on, so that resolution tests fail on any missing registration.
/// </summary>
internal static class ValidatedApplicationProvider
{
    /// <summary>
    /// Builds the provider.
    /// </summary>
    /// <returns>The provider. The caller disposes it.</returns>
    public static ServiceProvider Build()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        services.AddSingleton(Substitute.For<IConfigLoader>());
        services.AddSingleton(Substitute.For<ISolutionReader>());
        services.AddSingleton(Substitute.For<IProjectReferenceReaderFactory>());
        services.AddSingleton(Substitute.For<IFilterStore>());
        services.AddSingleton(Substitute.For<IProgressReporter>());
        services.AddSingleton(Substitute.For<IEnvironmentProbe>());
        services.AddSingleton(Substitute.For<IFileSystemProbe>());
        services.AddSingleton(Substitute.For<IConfigWriter>());
        services.AddSingleton(Substitute.For<IInstallInspector>());
        services.AddSingleton(Substitute.For<IReleaseFeed>());
        services.AddSingleton(Substitute.For<IArchiveExtractor>());
        services.AddSingleton(Substitute.For<IBinaryReplacer>());
        services.AddSingleton(Substitute.For<IBinaryProbe>());
        var options = new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true };
        return services.BuildServiceProvider(options);
    }
}
