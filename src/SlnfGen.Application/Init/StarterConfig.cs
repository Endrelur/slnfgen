using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Init;

/// <summary>
/// Defines the configuration that init writes: one solution, and one filter that lists every project except the tests.
/// </summary>
internal static class StarterConfig
{
    private const string DefaultFilterName = "default";
    private const string TestProjectsPattern = "**/*Tests*";

    /// <summary>
    /// Creates the starter configuration for a config file and the solution it points at.
    /// </summary>
    /// <param name="configPath">The full path of the configuration file that will hold the configuration.</param>
    /// <param name="solutionPath">The full path of the solution.</param>
    /// <returns>The configuration, with the solution path relative to the configuration folder.</returns>
    public static SlnfGenConfig Create(ProjectPath configPath, ProjectPath solutionPath)
    {
        ProjectPath configDirectory = configPath.Directory;
        string solutionInConfig = ProjectPath.Relative(fromDirectory: configDirectory, toPath: solutionPath).Value;
        FilterSpec defaultFilter = new(
            Name: DefaultFilterName,
            Solution: null,
            Output: new OutputSpec(Directory: null, FileName: null),
            Include: [],
            Exclude: [new SelectionRule(Pattern: TestProjectsPattern, WithDependencies: false)]);

        return new SlnfGenConfig(
            ConfigDirectory: configDirectory.Value,
            Solution: solutionInConfig,
            Properties: new Dictionary<string, string>(StringComparer.Ordinal),
            Filters: [defaultFilter]);
    }
}
