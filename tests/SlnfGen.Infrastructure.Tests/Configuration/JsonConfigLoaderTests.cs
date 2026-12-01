using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Filters;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that the config loader maps every field of a valid configuration file to the typed model, and that omitted
/// fields take their defaults.
/// </summary>
public sealed class JsonConfigLoaderTests : IDisposable
{
    private const string SpecExample = """
        {
          "$schema": "https://raw.githubusercontent.com/Endrelur/slnfgen/main/schema/slnfgen.schema.json",
          "solution": "src/MyApp.slnx",
          "properties": { "RepoRoot": "." },
          "filters": [
            {
              "name": "backend",
              "output": { "directory": "filters", "fileName": "backend.slnf" },
              "include": [
                { "project": "MyApp.Api", "withDependencies": true },
                { "project": "src/Shared/**", "withDependencies": false }
              ],
              "exclude": [
                { "project": "**/*.Tests", "withDependencies": false }
              ]
            }
          ]
        }
        """;

    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Load_SpecExample_MapsEveryField()
    {
        string configPath = directory.WriteText("slnfgen.json", SpecExample);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        ConfigAssertions.ShouldMatchSpecExample(config, directory.FullPath);
    }

    [Fact]
    public void Load_OmittedProperties_ReturnsEmptyDictionary()
    {
        string configPath = directory.WriteText("slnfgen.json", """
            { "solution": "App.sln", "filters": [ { "name": "all" } ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Properties.ShouldBeEmpty();
    }

    [Fact]
    public void Load_OmittedOutputAndRules_UsesDefaults()
    {
        string configPath = directory.WriteText("slnfgen.json", """
            { "solution": "App.sln", "filters": [ { "name": "all" } ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        FilterSpec filter = config.Filters[0];
        filter.Output.ShouldBe(new OutputSpec(Directory: null, FileName: null));
        filter.Include.ShouldBeEmpty();
        filter.Exclude.ShouldBeEmpty();
    }

    [Fact]
    public void Load_RuleWithoutWithDependencies_DefaultsToFalse()
    {
        string configPath = directory.WriteText("slnfgen.json", """
            { "solution": "App.sln", "filters": [ { "name": "all", "include": [ { "project": "A" } ] } ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Filters[0].Include.ShouldBe([new SelectionRule(Pattern: "A", WithDependencies: false)]);
    }

    [Fact]
    public void Load_FilterWithOwnSolution_KeepsThatSolution()
    {
        string configPath = directory.WriteText("slnfgen.json", """
            { "solution": "App.sln", "filters": [ { "name": "tools", "solution": "Tools/Tools.slnx" } ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Filters[0].Solution.ShouldBe("Tools/Tools.slnx");
    }

    [Fact]
    public void Load_ByteOrderMark_Loads()
    {
        string configPath = directory.WriteWithByteOrderMark("slnfgen.json", """
            { "solution": "App.sln", "filters": [ { "name": "all" } ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Solution.ShouldBe("App.sln");
    }

    [Fact]
    public void Load_RelativeConfigPath_ResolvesConfigDirectoryToFullPath()
    {
        string configPath = directory.WriteText("slnfgen.json", """
            { "solution": "App.sln", "filters": [ { "name": "all" } ] }
            """);
        string relativePath = Path.GetRelativePath(Environment.CurrentDirectory, configPath);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(relativePath));

        config.ConfigDirectory.ShouldBe(directory.FullPath);
    }
}
