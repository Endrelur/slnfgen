using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that generate survives a property value of a million characters: the reference that uses it is reported as
/// unresolved, the run succeeds, and the output stays small because the long text is never printed in full.
/// </summary>
public sealed class HugePropertyEndToEndTests : IDisposable
{
    private const int HugeValueLength = 1_000_000;
    private const int OutputLimitChars = 16 * 1024;

    private readonly TempDirectory folder = new();

    /// <summary>
    /// Removes the folder that the test used.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public async Task Generate_ReferenceExpandingToAMillionCharacters_ExitsZeroWithASmallReport()
    {
        string reference = string.Concat(Enumerable.Repeat("$(P)", 200));
        string configPath = WriteSolution(reference, new string('a', HugeValueLength));

        Task<CliRunResult> run = Task.Run(
            () => CliTestHost.WithRealUseCases().Run("generate", configPath),
            TestContext.Current.CancellationToken);
        CliRunResult result = await run.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

        result.ExitCode.ShouldBe(0);
        result.Output.Length.ShouldBeLessThan(OutputLimitChars);
        result.Output.ShouldContain("GEN002");
        result.Output.ShouldNotContain(new string('a', 201));
    }

    private string WriteSolution(string reference, string propertyValue)
    {
        folder.WriteText("App.slnx", "<Solution>\n  <Project Path=\"App/App.csproj\" />\n</Solution>\n");
        folder.WriteText(
            "App/App.csproj",
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n"
            + $"    <ProjectReference Include=\"{reference}\" />\n"
            + "  </ItemGroup>\n</Project>\n");
        return folder.WriteText(
            "slnfgen.json",
            $"{{ \"solution\": \"App.slnx\", \"properties\": {{ \"P\": \"{propertyValue}\" }}, "
            + "\"filters\": [ { \"name\": \"app\" } ] }");
    }
}
