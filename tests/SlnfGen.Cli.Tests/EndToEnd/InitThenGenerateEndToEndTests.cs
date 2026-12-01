using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks the first-run flow a new user follows: init finds the single solution in the folder and writes a configuration, and
/// generate then writes the default filter, which lists every project of the solution.
/// </summary>
public sealed class InitThenGenerateEndToEndTests : IDisposable
{
    private const string DefaultFilterFileName = "default.slnf";

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a folder that holds one XML solution with two application projects and one test project.
    /// </summary>
    public InitThenGenerateEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj", "src/Tests/App.Tests/App.Tests.csproj")
            .WriteProject("src/A/A.csproj", "..\\B\\B.csproj")
            .WriteProject("src/B/B.csproj")
            .WriteProject("src/Tests/App.Tests/App.Tests.csproj", "..\\..\\A\\A.csproj");
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Init_InAFolderWithOneSolution_WritesAConfigThatPointsAtIt()
    {
        var host = CliTestHost.WithRealUseCases();
        host.Environment.WorkingDirectory = folder.FullPath;

        CliRunResult result = host.Run("init");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(repository.ReadText(SampleRepositoryBuilder.DefaultConfigFileName));
        document.RootElement.GetProperty("solution").GetString().ShouldBe("App.slnx");
    }

    [Fact]
    public void InitThenGenerate_WritesTheDefaultFilterWithEveryProject()
    {
        var initHost = CliTestHost.WithRealUseCases();
        initHost.Environment.WorkingDirectory = folder.FullPath;
        initHost.Run("init").ExitCode.ShouldBe(0);

        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        result.ExitCode.ShouldBe(0);
        repository.ReadText(DefaultFilterFileName).ShouldBe(
            """
            {
              "solution": {
                "path": "App.slnx",
                "projects": [
                  "src\\A\\A.csproj",
                  "src\\B\\B.csproj",
                  "src\\Tests\\App.Tests\\App.Tests.csproj"
                ]
              }
            }

            """);
    }
}
