using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Runs generate on small real samples and checks the written filter and the findings: an exclude that asks for its
/// dependencies removes them, a reference cycle is a warning that names its filter, and a project file that cannot be
/// parsed is an input error while the other filters are still written.
/// </summary>
public sealed class DependencyAndCycleEndToEndTests : IDisposable
{
    private const int Success = 0;
    private const int InputError = 4;

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Creates an empty sample that each test fills.
    /// </summary>
    public DependencyAndCycleEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder);
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Generate_ExcludeWithDependencies_OmitsTheDependenciesOfTheExcludedProject()
    {
        repository
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj", "src/C/C.csproj")
            .WriteProject("src/A/A.csproj", "..\\B\\B.csproj")
            .WriteProject("src/B/B.csproj", "..\\C\\C.csproj")
            .WriteProject("src/C/C.csproj");
        repository.WriteConfig("""
            {
              "solution": "App.slnx",
              "filters": [
                {
                  "name": "chain",
                  "include": [ { "project": "A", "withDependencies": true } ],
                  "exclude": [ { "project": "B", "withDependencies": true } ]
                }
              ]
            }
            """);

        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        result.ExitCode.ShouldBe(Success);
        GeneratedJson.ProjectsOf(repository.ReadText("chain.slnf")).ShouldBe(["src\\A\\A.csproj"]);
    }

    [Fact]
    public void Generate_TwoProjectsInACycle_ExitsWithSuccessAndReportsSel003NamingTheFilter()
    {
        repository
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj")
            .WriteProject("src/A/A.csproj", "..\\B\\B.csproj")
            .WriteProject("src/B/B.csproj", "..\\A\\A.csproj");
        repository.WriteConfig("""
            { "solution": "App.slnx", "filters": [ { "name": "loop", "include": [ { "project": "A", "withDependencies": true } ] } ] }
            """);
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json");

        result.ExitCode.ShouldBe(Success);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        (GeneratedJson.FindingOf(document, "SEL003").GetProperty("message").GetString() ?? string.Empty).ShouldContain("Filter 'loop'");
    }

    [Fact]
    public void Generate_WithAnUnparseableProject_ExitsWithInputErrorAndWritesTheOtherFilters()
    {
        repository
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj")
            .WriteProject("src/A/A.csproj")
            .WriteProject("src/B/B.csproj");
        File.WriteAllText(Path.Combine(repository.Root, "src/B/B.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\">");
        repository.WriteConfig("""
            {
              "solution": "App.slnx",
              "filters": [
                { "name": "alpha", "include": [ { "project": "A" } ] },
                { "name": "beta", "include": [ { "project": "B" } ] }
              ]
            }
            """);
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json");

        result.ExitCode.ShouldBe(InputError);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        string severity = GeneratedJson.FindingOf(document, "GEN003").GetProperty("severity").GetString() ?? string.Empty;
        string.Equals(severity, "error", StringComparison.OrdinalIgnoreCase).ShouldBeTrue(severity);
        File.Exists(Path.Combine(repository.Root, "alpha.slnf")).ShouldBeTrue();
    }
}
