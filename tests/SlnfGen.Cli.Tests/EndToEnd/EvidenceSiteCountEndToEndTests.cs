using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json.Nodes;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks the JSON evidence of a construct whose sites are cut: the site count is the count before the cut, not the number of
/// sites that are listed.
/// </summary>
public sealed class EvidenceSiteCountEndToEndTests : IDisposable
{
    private const int ProjectCount = 51;
    private const string Property = "NoSuchProperty";
    private readonly TempDirectory folder = new();
    private readonly string configPath;

    /// <summary>
    /// Writes a solution of 51 projects, each of which references one library through an item whose include reads the same
    /// undefined property, so that each project is one site of that property.
    /// </summary>
    public EvidenceSiteCountEndToEndTests()
    {
        string[] paths = [.. Enumerable.Range(0, ProjectCount).Select(index => $"src/P{index}/P{index}.csproj")];
        const string library = "src/Lib/Lib.csproj";
        var repository = new SampleRepositoryBuilder(folder);
        string[] solutionPaths = [.. paths, library];
        repository.WriteXmlSolution("App.slnx", solutionPaths);
        folder.WriteText(library, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        foreach (string path in paths)
        {
            folder.WriteText(
                path,
                $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="$({Property})../Lib/Lib.csproj" />
                  </ItemGroup>
                </Project>
                """);
        }

        string projects = string.Join(", ", paths.Select(path => $"{{ \"project\": \"{path}\" }}"));
        configPath = repository.WriteConfig(
            $$"""
            {
              "solution": "App.slnx",
              "filters": [ { "name": "all", "include": [ {{projects}} ] } ]
            }
            """);
    }

    /// <summary>
    /// Removes the solution that the test wrote.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Generate_JsonSiteCountOfACutList_IsTheCountBeforeTheCut()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", configPath, "--format", "json", "--no-animation");

        result.ExitCode.ShouldBe(0);
        JsonArray findings = JsonNode.Parse(host.RawOutput.Text)!["findings"]!.AsArray();
        JsonObject element = findings
            .Select(node => node!.AsObject())
            .Where(finding => string.Equals(finding["id"]!.GetValue<string>(), "GEN007", StringComparison.Ordinal))
            .SelectMany(finding => finding["evidence"]!.AsArray())
            .Select(node => node!.AsObject())
            .Single(item => string.Equals(item["properties"]!.ToJsonString(), $"[\"{Property}\"]", StringComparison.Ordinal));
        element["kind"]!.GetValue<string>().ShouldBe("undefinedProperty");
        element["siteCount"]!.GetValue<int>().ShouldBe(ProjectCount);
        element["sites"]!.AsArray().Count.ShouldBe(50);
        element["truncated"]!.GetValue<bool>().ShouldBeTrue();
    }
}
