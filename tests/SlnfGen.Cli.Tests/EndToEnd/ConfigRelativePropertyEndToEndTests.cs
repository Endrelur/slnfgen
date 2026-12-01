using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that a property value is a path relative to the configuration file, not to the solution. The configuration sits in
/// a subfolder of the solution folder, so the two bases differ: RepoRoot ".." means the solution folder only when the
/// configuration is read relative to its own folder.
/// </summary>
public sealed class ConfigRelativePropertyEndToEndTests : IDisposable
{
    private const string FilterName = "a-with-dependencies";
    private const string UnresolvedFindingId = "GEN001";
    private const string UnresolvedTextFindingId = "GEN002";

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;
    private readonly string configPath;

    /// <summary>
    /// Writes a solution at the root with two projects, where A references B through the RepoRoot property, and a
    /// configuration in the build subfolder that sets RepoRoot to the parent folder.
    /// </summary>
    public ConfigRelativePropertyEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj")
            .WriteProject("src/B/B.csproj");
        folder.WriteText(
            "src/A/A.csproj",
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="$(RepoRoot)src\B\B.csproj" />
              </ItemGroup>
            </Project>
            """);
        configPath = repository.WriteConfig(
            """
            {
              "solution": "../App.slnx",
              "properties": { "RepoRoot": ".." },
              "filters": [
                { "name": "a-with-dependencies", "include": [ { "project": "A", "withDependencies": true } ] }
              ]
            }
            """,
            relativePath: "build/slnfgen.json");
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Generate_ConfigInSubfolder_ResolvesThePropertyAgainstTheConfigFolder()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", configPath, "--format", "json", "--no-animation");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        FindingIds(document).ShouldBeEmpty();
        ProjectCountOf(document, FilterName).ShouldBe(2);
    }

    [Fact]
    public void Doctor_ConfigInSubfolder_ResolvesThePropertyAgainstTheConfigFolder()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("doctor", configPath, "--format", "json", "--no-animation");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        FindingIds(document).Where(IsReferenceFinding).ShouldBeEmpty();
    }

    private static bool IsReferenceFinding(string id)
    {
        return id is UnresolvedFindingId or UnresolvedTextFindingId;
    }

    private static string[] FindingIds(JsonDocument document)
    {
        return document.RootElement.GetProperty("findings").EnumerateArray()
            .Select(finding => finding.GetProperty("id").GetString() ?? string.Empty)
            .ToArray();
    }

    private static int ProjectCountOf(JsonDocument document, string filterName)
    {
        return document.RootElement.GetProperty("filters").EnumerateArray()
            .Single(filter => string.Equals(filter.GetProperty("name").GetString(), filterName, StringComparison.Ordinal))
            .GetProperty("projectCount").GetInt32();
    }
}
