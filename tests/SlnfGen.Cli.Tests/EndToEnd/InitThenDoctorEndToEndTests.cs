using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that the starter configuration from init passes doctor on a solution with no test projects. The starter used to
/// exclude test projects by name, which matched nothing there and made doctor fail with SEL001.
/// </summary>
public sealed class InitThenDoctorEndToEndTests : IDisposable
{
    private readonly TempDirectory folder = new();

    /// <summary>
    /// Writes a folder that holds one XML solution with two application projects and no test project.
    /// </summary>
    public InitThenDoctorEndToEndTests()
    {
        new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj")
            .WriteProject("src/A/A.csproj", "..\\B\\B.csproj")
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
    public void InitThenDoctor_OnASolutionWithoutTests_ExitsZero()
    {
        var initHost = CliTestHost.WithRealUseCases();
        initHost.Environment.WorkingDirectory = folder.FullPath;
        initHost.Run("init").ExitCode.ShouldBe(0);

        CliRunResult result = CliTestHost.WithRealUseCases().Run("doctor", Path.Combine(folder.FullPath, "slnfgen.json"));

        result.ExitCode.ShouldBe(0);
    }
}
