using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks the JSON output of a generate run on a sample whose reference uses a property: without the property the run reports
/// GEN002 and drops the reference, and when the configuration defines the property the reference resolves and the warning goes.
/// </summary>
public sealed class JsonFindingsEndToEndTests : IDisposable
{
    private const string UnknownPropertyFindingId = "GEN007";

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a two-project sample in which A references B through the RepoRoot property.
    /// </summary>
    public JsonFindingsEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj")
            .WriteProject("src/A/A.csproj", "$(RepoRoot)/src/B/B.csproj")
            .WriteProject("src/B/B.csproj");
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void JsonOutput_WithAnUndefinedProperty_ReportsGen002AndDropsTheReference()
    {
        repository.WriteConfig(ConfigWithProperties(properties: null));
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        FindingIds(document).ShouldContain(UnknownPropertyFindingId, StringComparer.Ordinal);
        FindingMessage(document, UnknownPropertyFindingId).ShouldContain("Property 'RepoRoot' is not defined");
        ProjectCountOf(document).ShouldBe(1);
    }

    [Fact]
    public void JsonOutput_WithTheProperty_ResolvesTheReferenceWithoutAGen002Finding()
    {
        repository.WriteConfig(ConfigWithProperties(properties: "\"RepoRoot\": \".\""));
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        FindingIds(document).ShouldBeEmpty();
        ProjectCountOf(document).ShouldBe(2);
    }

    private static string ConfigWithProperties(string? properties)
    {
        string propertiesLine = properties is null ? string.Empty : $"  \"properties\": {{ {properties} }},\n";
        return $$"""
            {
              "solution": "App.slnx",
            {{propertiesLine}}  "filters": [
                { "name": "all-apps", "include": [ { "project": "A", "withDependencies": true } ] }
              ]
            }
            """;
    }

    private static string[] FindingIds(JsonDocument document)
    {
        return document.RootElement.GetProperty("findings").EnumerateArray()
            .Select(finding => finding.GetProperty("id").GetString() ?? string.Empty)
            .ToArray();
    }

    private static string FindingMessage(JsonDocument document, string id)
    {
        JsonElement finding = document.RootElement.GetProperty("findings").EnumerateArray()
            .Single(candidate => string.Equals(candidate.GetProperty("id").GetString(), id, StringComparison.Ordinal));
        return finding.GetProperty("message").GetString() ?? string.Empty;
    }

    private static int ProjectCountOf(JsonDocument document)
    {
        return document.RootElement.GetProperty("filters")[0].GetProperty("projectCount").GetInt32();
    }
}
