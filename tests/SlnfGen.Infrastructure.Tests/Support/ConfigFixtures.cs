using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Filters;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Builds the configurations that the configuration tests write, so that each test states only what it checks.
/// </summary>
internal static class ConfigFixtures
{
    /// <summary>
    /// The schema reference that the writer adds when asked to.
    /// </summary>
    public const string SchemaReference =
        "https://raw.githubusercontent.com/Endrelur/slnfgen/main/schema/slnfgen.schema.json";

    /// <summary>
    /// Creates the smallest configuration that init writes: one filter that excludes the test projects.
    /// </summary>
    /// <param name="configDirectory">The folder the configuration belongs to.</param>
    /// <returns>The configuration.</returns>
    public static SlnfGenConfig Minimal(string configDirectory)
    {
        return new SlnfGenConfig(
            ConfigDirectory: configDirectory,
            Solution: "App.slnx",
            Properties: new Dictionary<string, string>(StringComparer.Ordinal),
            Filters:
            [
                new FilterSpec(
                    Name: "default",
                    Solution: null,
                    Output: new OutputSpec(Directory: null, FileName: null),
                    Include: [],
                    Exclude: [new SelectionRule(Pattern: "**/*Tests*", WithDependencies: false)]),
            ]);
    }

    /// <summary>
    /// Creates a configuration that uses every field, so that a round trip checks all of them.
    /// </summary>
    /// <param name="configDirectory">The folder the configuration belongs to.</param>
    /// <returns>The configuration.</returns>
    public static SlnfGenConfig Rich(string configDirectory)
    {
        return new SlnfGenConfig(
            ConfigDirectory: configDirectory,
            Solution: "src/MyApp.slnx",
            Properties: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["RepoRoot"] = ".",
                ["Configuration"] = "Debug",
            },
            Filters:
            [
                new FilterSpec(
                    Name: "backend",
                    Solution: "Tools/Tools.slnx",
                    Output: new OutputSpec(Directory: "filters", FileName: "backend.slnf"),
                    Include:
                    [
                        new SelectionRule(Pattern: "MyApp.Api", WithDependencies: true),
                        new SelectionRule(Pattern: "src/Shared/**", WithDependencies: false),
                    ],
                    Exclude: [new SelectionRule(Pattern: "**/*.Tests", WithDependencies: false)]),
                new FilterSpec(
                    Name: "front",
                    Solution: null,
                    Output: new OutputSpec(Directory: null, FileName: null),
                    Include: [],
                    Exclude: []),
            ]);
    }
}
