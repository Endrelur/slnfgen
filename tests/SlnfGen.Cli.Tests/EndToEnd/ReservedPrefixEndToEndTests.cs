using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks the edges of the reserved property prefix from the command line: the colon form of a reserved name is refused as the dot
/// form is, and a name that only starts with the same letters, or is the bare prefix, is an ordinary property.
/// </summary>
public sealed class ReservedPrefixEndToEndTests : IDisposable
{
    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a solution with one project.
    /// </summary>
    public ReservedPrefixEndToEndTests()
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
    [InlineData("SlnfGen:OperatingSystems", "linux")]
    [InlineData("SlnfGen:MSBuildSdks.PackageFolder", "packages")]
    [InlineData("SlnfGen:Anything", "1")]
    public void Generate_WithAColonNamedReservedProperty_IsAConfigErrorThatNamesIt(string name, string value)
    {
        string configPath = WriteConfigWithProperty(name, value);
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", configPath, "--no-animation");

        result.ExitCode.ShouldBe(2);
        result.Output.ShouldContain(name);
        File.Exists(Path.Combine(folder.FullPath, "a.slnf")).ShouldBeFalse();
    }

    [Theory]
    [InlineData("SlnfGen", "1")]
    [InlineData("SlnfGenerator.Setting", "1")]
    public void Generate_WithAPropertyThatOnlyLooksReserved_IsAccepted(string name, string value)
    {
        string configPath = WriteConfigWithProperty(name, value);
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", configPath, "--no-animation");

        result.ExitCode.ShouldBe(0);
        File.Exists(Path.Combine(folder.FullPath, "a.slnf")).ShouldBeTrue();
    }

    private string WriteConfigWithProperty(string name, string value)
    {
        return repository.WriteConfig(
            $$"""
            {
              "solution": "App.slnx",
              "properties": { "{{name}}": "{{value}}" },
              "filters": [ { "name": "a", "include": [ { "project": "A" } ] } ]
            }
            """);
    }
}
