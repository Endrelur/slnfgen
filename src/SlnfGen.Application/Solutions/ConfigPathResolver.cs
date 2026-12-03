using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Works out where each filter reads its solution from and where its filter file is written, so that the relative
/// paths stored in the filter file always point at the solution.
/// </summary>
internal sealed class ConfigPathResolver(SlnfGenConfig config)
{
    private readonly ProjectPath configDirectory = ProjectPath.From(config.ConfigDirectory);
    private const string HomePrefix = "~";

    private readonly IReadOnlyDictionary<string, string> resolvedProperties = WithMSBuildSdks(
        WithOperatingSystems(
            PropertyValueResolver.ResolveAll(ProjectPath.From(config.ConfigDirectory), config.Properties),
            config.OperatingSystems),
        config);

    /// <summary>
    /// Gets the property values that project references substitute, with every path resolved against the folder of the
    /// configuration file. Generate and doctor both read them from here. They are resolved once, when the resolver is
    /// created, because every solution of a run uses the same values.
    /// </summary>
    public IReadOnlyDictionary<string, string> ResolvedProperties => resolvedProperties;

    /// <summary>
    /// Adds the package folder of the msbuildSdks option when the option reads SDKs. An absent folder is empty (the NuGet default,
    /// which the reader finds); a folder that starts with ~ is kept for the reader, which knows the user's home; another folder is
    /// resolved against the folder of the configuration file.
    /// </summary>
    private static IReadOnlyDictionary<string, string> WithMSBuildSdks(IReadOnlyDictionary<string, string> resolved, SlnfGenConfig config)
    {
        if (config.MSBuildSdks is not { Read: true } option)
        {
            return resolved;
        }

        string? folder = option.PackageFolder?.Trim();
        if (folder is null)
        {
            // Empty is the NuGet default for the user, which the reader finds (NUGET_PACKAGES, else ~/.nuget/packages).
            return new Dictionary<string, string>(resolved, StringComparer.OrdinalIgnoreCase)
            {
                [SlnfGenConfig.MSBuildSdksFolderProperty] = string.Empty,
            };
        }

        bool fromHome = string.Equals(folder, HomePrefix, StringComparison.Ordinal)
            || folder.StartsWith(HomePrefix + "/", StringComparison.Ordinal)
            || folder.StartsWith(HomePrefix + "\\", StringComparison.Ordinal);
        string value = fromHome
            ? folder
            : ProjectPath.From(config.ConfigDirectory).Combine(folder).Value;
        Dictionary<string, string> withFolder = new(resolved, StringComparer.OrdinalIgnoreCase)
        {
            [SlnfGenConfig.MSBuildSdksFolderProperty] = value,
        };
        return withFolder;
    }

    private static IReadOnlyDictionary<string, string> WithOperatingSystems(
        IReadOnlyDictionary<string, string> resolved,
        IReadOnlyList<string>? operatingSystems)
    {
        if (operatingSystems is null)
        {
            return resolved;
        }

        Dictionary<string, string> withSystems = new(resolved, StringComparer.OrdinalIgnoreCase)
        {
            [SlnfGenConfig.OperatingSystemsProperty] = string.Join(';', operatingSystems),
        };
        return withSystems;
    }

    /// <summary>
    /// Gets the full path of the solution a filter uses.
    /// </summary>
    /// <param name="filter">The filter whose solution is wanted.</param>
    /// <returns>The solution path, resolved against the configuration directory.</returns>
    public ProjectPath SolutionPathOf(FilterSpec filter)
    {
        string solutionText = filter.Solution ?? config.Solution;
        return configDirectory.Combine(solutionText);
    }

    /// <summary>
    /// Gets the full path of every solution the filters use, in filter order, with repeats.
    /// </summary>
    /// <param name="filters">The filters of the configuration.</param>
    /// <returns>One solution path per filter.</returns>
    public List<ProjectPath> SolutionPathsOf(IReadOnlyList<FilterSpec> filters)
    {
        return filters.Select(SolutionPathOf).ToList();
    }

    /// <summary>
    /// Gets the full path of every solution the filters use, each once, in the order the filters first name them.
    /// </summary>
    /// <returns>One solution path per distinct solution.</returns>
    public List<ProjectPath> DistinctSolutionPaths()
    {
        return SolutionPathsOf(config.Filters).Distinct().ToList();
    }

    /// <summary>
    /// Gets the full path of the filter file a filter is written to.
    /// </summary>
    /// <param name="filter">The filter whose output is wanted.</param>
    /// <returns>The output path, resolved against the configuration directory.</returns>
    public ProjectPath OutputPathOf(FilterSpec filter)
    {
        return filter.Output.PathIn(configDirectory, filter.Name);
    }

    /// <summary>
    /// Expresses the solution path of a filter relative to the folder of the filter file, as the filter file stores it.
    /// </summary>
    /// <param name="filter">The filter whose solution path is wanted.</param>
    /// <returns>The relative path with forward slashes.</returns>
    public string SolutionPathInFilter(FilterSpec filter)
    {
        ProjectPath outputDirectory = OutputPathOf(filter).Directory;
        return ProjectPath.Relative(fromDirectory: outputDirectory, toPath: SolutionPathOf(filter)).Value;
    }
}
