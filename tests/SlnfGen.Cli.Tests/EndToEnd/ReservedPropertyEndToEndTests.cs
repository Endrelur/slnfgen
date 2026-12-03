using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that the configuration cannot set a property whose name starts with the reserved prefix <c>SlnfGen.</c>: such a name
/// once reached the internal values of the operating systems and the msbuildSdks package folder (security review F1, F1b).
/// </summary>
public sealed class ReservedPropertyEndToEndTests : IDisposable
{
    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a solution with one project.
    /// </summary>
    public ReservedPropertyEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("App.slnx", "src/A/A.csproj")
            .WriteProject("src/A/A.csproj");
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Theory]
    [InlineData("SlnfGen.OperatingSystems", "")]
    [InlineData("SlnfGen.OperatingSystems", "x0;x1")]
    [InlineData("SlnfGen.MSBuildSdks.PackageFolder", "packages")]
    [InlineData("slnfgen.operatingsystem", "linux")]
    [InlineData("SLNFGEN.Anything", "1")]
    public void Generate_WithAReservedPropertyName_IsAConfigErrorThatNamesIt(string name, string value)
    {
        string configPath = repository.WriteConfig(
            $$"""
            {
              "solution": "App.slnx",
              "properties": { "{{name}}": "{{value}}" },
              "filters": [ { "name": "a", "include": [ { "project": "A" } ] } ]
            }
            """);
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", configPath, "--no-animation");

        result.ExitCode.ShouldBe(2);
        result.Output.ShouldContain(name);
        result.Output.ShouldContain("reserved");
        File.Exists(Path.Combine(folder.FullPath, "a.slnf")).ShouldBeFalse();
    }
}
