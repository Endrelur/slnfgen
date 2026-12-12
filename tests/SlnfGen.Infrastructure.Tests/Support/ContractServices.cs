using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Environment;
using SlnfGen.Contracts.FileSystem;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Install;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Releases;
using SlnfGen.Contracts.Solutions;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Lists the contract interfaces that the infrastructure must register, so that registration tests check one list.
/// </summary>
internal static class ContractServices
{
    /// <summary>
    /// Gets the service types that the infrastructure registers.
    /// </summary>
    public static Type[] All
    {
        get;
    } =
    [
        typeof(IConfigLoader),
        typeof(IConfigWriter),
        typeof(IConfigSchemaProvider),
        typeof(ISolutionReader),
        typeof(IProjectReferenceReaderFactory),
        typeof(IFilterStore),
        typeof(IEnvironmentProbe),
        typeof(IFileSystemProbe),
        typeof(IReleaseFeed),
        typeof(IArchiveExtractor),
        typeof(IInstallInspector),
        typeof(IBinaryReplacer),
        typeof(IBinaryProbe),
    ];
}
