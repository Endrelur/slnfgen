using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Environment;
using SlnfGen.Contracts.FileSystem;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Install;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Releases;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Filters;
using SlnfGen.Infrastructure.Install;
using SlnfGen.Infrastructure.Probes;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Releases;
using SlnfGen.Infrastructure.Solutions;

namespace SlnfGen.Infrastructure.DependencyInjection;

/// <summary>
/// Registers the infrastructure adapters with a service collection, so that the composition root can resolve each one
/// through its contract.
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Registers every infrastructure adapter under its contract as a singleton. The adapters are stateless, so one
    /// instance serves every use case.
    /// </summary>
    /// <param name="services">The collection to add the registrations to.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IConfigLoader, JsonConfigLoader>();
        services.AddSingleton<IConfigWriter, JsonConfigWriter>();
        services.AddSingleton<IConfigSchemaProvider, ConfigSchema>();
        services.AddSingleton<ISolutionReader, SolutionReader>();
        services.AddSingleton<IProjectReferenceReaderFactory, ProjectReferenceReaderFactory>();
        services.AddSingleton<IFilterStore, SlnfFileStore>();
        services.AddSingleton<IFileSystemProbe, FileSystemProbe>();
        services.AddSingleton<IEnvironmentProbe>(provider => new EnvironmentProbe(
            host: new SystemHostFacts(),
            variables: new SystemEnvironmentVariables(),
            fileSystem: provider.GetRequiredService<IFileSystemProbe>()));
        services.AddSingleton<IReleaseFeed>(_ => ReleaseFeeds.CreateSystemFeed());
        services.AddSingleton<IArchiveExtractor, ArchiveExtractor>();
        services.AddSingleton<IInstallInspector>(_ => new InstallInspector(new SystemPlatformFacts()));
        services.AddSingleton<IBinaryReplacer>(_ => new FileBinaryReplacer(new SystemReplacementFiles(), new SystemPlatformFacts()));
        services.AddSingleton<IBinaryProbe>(_ => new ProgramVersionProbe(ProbeLimits.Standard));
        return services;
    }
}
