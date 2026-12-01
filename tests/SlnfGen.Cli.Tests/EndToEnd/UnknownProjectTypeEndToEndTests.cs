using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks a <c>.slnx</c> that lists a project of a type the solution library does not know, with no Type attribute. The
/// project is listed like any other. Its file is then read as an MSBuild project: its references count when it is XML, and
/// when it is not XML it is reported as GEN003 while the run continues.
/// </summary>
public sealed class UnknownProjectTypeEndToEndTests : IDisposable
{
    private const int InputError = 4;

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Starts a repository whose solution lists a .csproj and a .pyproj that the library does not know.
    /// </summary>
    public UnknownProjectTypeEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder);
        repository.WriteConfig("""
            {
              "solution": "App.slnx",
              "filters": [
                { "name": "everything", "include": [] }
              ]
            }
            """);
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Generate_WithAPyprojThatIsMSBuildXml_ListsItAndReadsItsReferences()
    {
        folder.WriteText("App.slnx", """
            <Solution>
              <Project Path="src/A/A.csproj" />
              <Project Path="src/P/P.pyproj" />
            </Solution>
            """);
        repository.WriteProject("src/A/A.csproj");
        repository.WriteProject("src/P/P.pyproj", "..\\A\\A.csproj");
        repository.WriteConfig("""
            {
              "solution": "App.slnx",
              "filters": [
                { "name": "p-closure", "include": [ { "project": "P", "withDependencies": true } ] }
              ]
            }
            """);

        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        result.ExitCode.ShouldBe(0);
        FilterFileJson.ProjectsOf(repository.ReadText("p-closure.slnf")).Length.ShouldBe(2);
    }

    [Fact]
    public void Generate_WithAPyprojThatIsNotXml_ReportsGen003AndStillWritesTheFilter()
    {
        folder.WriteText("App.slnx", """
            <Solution>
              <Project Path="src/A/A.csproj" />
              <Project Path="src/P/P.pyproj" />
            </Solution>
            """);
        repository.WriteProject("src/A/A.csproj");
        folder.WriteText("src/P/P.pyproj", "print('not an MSBuild project')\n");

        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        result.ExitCode.ShouldBe(InputError);
        result.Output.ShouldContain("GEN003");
        FilterFileJson.ProjectsOf(repository.ReadText("everything.slnf")).Length.ShouldBe(2);
    }
}
