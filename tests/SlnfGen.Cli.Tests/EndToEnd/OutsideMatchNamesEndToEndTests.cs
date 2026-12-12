using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that the names of files that a wildcard import matches outside the solution folder stay out of the report also when
/// the files can be read and raise findings of their own, and when the pattern reaches them through a symbolic link that the
/// repository holds: a path is outside by where it leads, not by how it is spelled.
/// </summary>
public sealed class OutsideMatchNamesEndToEndTests : IDisposable
{
    private readonly TempDirectory folder = new();
    private readonly TempDirectory outside = new();

    /// <summary>
    /// Removes the sample and the outside folder.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
        outside.Dispose();
    }

    [Theory]
    [InlineData("json")]
    [InlineData("text")]
    public void ReadableOutsideMatch_ThatReadsAnUndefinedProperty_IsReportedWithoutItsName(string format)
    {
        outside.WriteText("cfg/secret_readable_name.props", "<Project><ItemGroup><ProjectReference Include=\"$(UndefinedProbe)/B.csproj\" /></ItemGroup></Project>");
        string configPath = WriteSample(outside.FullPath.Replace('\\', '/') + "/cfg/*.props");

        string output = Run(configPath, format);

        output.ShouldContain("UndefinedProbe");
        output.ShouldNotContain("secret_readable_name");
        output.ShouldContain("matches outside the solution folder");
    }

    [Theory]
    [InlineData("json")]
    [InlineData("text")]
    public void MatchesThroughALinkThatLeavesTheSolution_AreOutside_AndNotNamed(string format)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a symbolic link to a folder needs rights on Windows");
        outside.WriteText(".ssh/id_secret_key", "-----BEGIN KEY-----");
        outside.WriteText(".ssh/known_secret_hosts", "host ssh-ed25519 AAAA");
        Directory.CreateSymbolicLink(Path.Combine(folder.FullPath, "root"), outside.FullPath);
        string configPath = WriteSample("../../root/.ssh/*");

        string output = Run(configPath, format);

        output.ShouldNotContain("id_secret_key");
        output.ShouldNotContain("known_secret_hosts");
        output.ShouldContain("matches 2 files outside the solution folder");
    }

    private string WriteSample(string pattern)
    {
        new SampleRepositoryBuilder(folder).WriteXmlSolution("App.slnx", "src/A/A.csproj");
        folder.WriteText(
            "src/A/A.csproj",
            $$"""
            <Project Sdk="Microsoft.NET.Sdk">
              <Import Project="{{pattern}}" />
            </Project>
            """);
        return folder.WriteText(
            "slnfgen.json",
            """
            {
              "solution": "App.slnx",
              "filters": [ { "name": "a", "include": [ { "project": "A" } ] } ]
            }
            """);
    }

    private static string Run(string configPath, string format)
    {
        var host = CliTestHost.WithRealUseCases();
        bool json = string.Equals(format, "json", StringComparison.Ordinal);
        CliRunResult result = json
            ? host.Run("generate", configPath, "--format", "json", "--no-animation")
            : host.Run("generate", configPath, "-v", "--no-animation");
        result.ExitCode.ShouldBe(0);
        return json ? host.RawOutput.Text : result.Output;
    }
}
