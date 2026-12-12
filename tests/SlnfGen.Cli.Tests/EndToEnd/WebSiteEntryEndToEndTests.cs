using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks a classic solution that lists a web site by its address, as Umbraco's solution does. The entry is information:
/// generate and doctor write the filters and exit 0, with GEN008 and without GEN003 or DOC021.
/// </summary>
public sealed class WebSiteEntryEndToEndTests : IDisposable
{
    private const string WebSiteTypeId = "{E24C65DC-7377-472B-9ABA-BC803B73C61A}";
    private const string WebSiteName = "Umbraco.Web.UI.Client";
    private const string WebSiteAddress = "http://localhost:3961";
    private const string ProjectTypeId = "{9A19103F-16F7-4668-BE54-9A1E7A4F7556}";

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a solution with project A and the web site entry, and a configuration with two filters: the closure of A and
    /// a filter whose include names the web site.
    /// </summary>
    public WebSiteEntryEndToEndTests()
    {
        folder.WriteText("App.sln", SolutionWithWebSite());
        repository = new SampleRepositoryBuilder(folder).WriteProject("src/A/A.csproj");
        repository.WriteConfig(ConfigWithWebSiteFilter);
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Generate_SolutionWithWebSite_ExitsZeroWritesTheFilterAndReportsGen008()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        FindingIdsOf(document).ShouldNotContain("GEN003", StringComparer.Ordinal);
        GeneratedJson.FindingOf(document, "GEN008").GetProperty("severity").GetString().ShouldBe("info");
        GeneratedJson.ProjectsOf(repository.ReadText("a-closure.slnf")).ShouldBe(["src\\A\\A.csproj"]);
    }

    [Fact]
    public void Generate_FilterNamingTheWebSite_NeverListsIt()
    {
        var host = CliTestHost.WithRealUseCases();

        host.Run("generate", repository.ConfigPath, "--format", "json");

        using var document = JsonDocument.Parse(host.RawOutput.Text);
        GeneratedJson.FindingOf(document, "SEL001").GetProperty("severity").GetString().ShouldBe("warning");
        GeneratedJson.ProjectsOf(repository.ReadText("by-web-site-name.slnf")).ShouldBeEmpty();
    }

    [Fact]
    public void Doctor_SolutionWithWebSite_ReportsGen008WithoutDoc021AndExitsZero()
    {
        // The filter that names the web site matches nothing, which doctor reports as an error (SEL001), so this
        // configuration has the closure filter only.
        repository.WriteConfig(ConfigWithClosureOnly);
        CliRunResult result = CliTestHost.WithRealUseCases().Run("doctor", repository.ConfigPath);

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("GEN008");
        // DOC021 counts the projects that the solution lists as files: the web site is not one of them, so the check
        // reports the one project A as present and no missing project.
        result.Output.ShouldContain("All 1 project(s) of solution");
        result.Output.ShouldNotContain("is listed in solution");
        result.Output.ShouldNotContain("GEN003");
    }

    private const string ConfigWithWebSiteFilter = """
        {
          "solution": "App.sln",
          "filters": [
            { "name": "a-closure", "include": [ { "project": "A", "withDependencies": true } ] },
            { "name": "by-web-site-name", "include": [ { "project": "Umbraco.Web.UI.Client" } ] }
          ]
        }
        """;

    private const string ConfigWithClosureOnly = """
        {
          "solution": "App.sln",
          "filters": [
            { "name": "a-closure", "include": [ { "project": "A", "withDependencies": true } ] }
          ]
        }
        """;

    private static string[] FindingIdsOf(JsonDocument document)
    {
        return document.RootElement.GetProperty("findings").EnumerateArray()
            .Select(finding => finding.GetProperty("id").GetString() ?? string.Empty)
            .ToArray();
    }

    private static string SolutionWithWebSite()
    {
        return string.Join(
            "\n",
            "Microsoft Visual Studio Solution File, Format Version 12.00",
            $"Project(\"{ProjectTypeId}\") = \"A\", \"src\\A\\A.csproj\", \"{{11111111-1111-1111-1111-111111111111}}\"",
            "EndProject",
            $"Project(\"{WebSiteTypeId}\") = \"{WebSiteName}\", \"{WebSiteAddress}\", \"{{22222222-2222-2222-2222-222222222222}}\"",
            "EndProject",
            "Global",
            "EndGlobal",
            string.Empty);
    }
}
