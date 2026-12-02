using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks the summary findings of a generate run on a project that uses twelve undefined properties: one GEN007 with the
/// count, the first ten names in the message, and every name in the JSON details and at verbose output. Environment
/// variables are not read, so a variable named like a property does not define it.
/// </summary>
public sealed class SummaryFindingsEndToEndTests : IDisposable
{
    private const int UndefinedCount = 12;
    private const string EnvironmentName = "TF_BUILD";
    private const int NamesInTotal = UndefinedCount + 1;
    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a two-project sample in which A uses twelve undefined properties and references B.
    /// </summary>
    public SummaryFindingsEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj")
            .WriteProject("src/A/A.csproj", "../B/B.csproj")
            .WriteProject("src/B/B.csproj");
        File.WriteAllText(Path.Combine(repository.Root, "src", "A", "A.csproj"), ProjectWithUndefinedProperties());
        repository.WriteConfig(Config());
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void JsonOutput_ManyUndefinedProperties_ReportsOneGen007WithAllNamesInDetails()
    {
        var host = CliTestHost.WithRealUseCases();
        CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json", "--no-animation");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        (Gen007(document).GetProperty("message").GetString() ?? string.Empty)
            .ShouldContain($"{NamesInTotal} properties are not defined");
        Gen007(document).GetProperty("details").EnumerateArray().Count().ShouldBe(NamesInTotal);
    }

    [Fact]
    public void TextOutput_ManyUndefinedProperties_ShowsTheFirstTenAndNoDetailLines()
    {
        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath, "--no-animation");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("TF_BUILD, Undefined01, Undefined02");
        result.Output.ShouldContain("and 3 more");
        result.Output.ShouldNotContain("Undefined10: first used");
    }

    [Fact]
    public void TextOutput_ManyUndefinedPropertiesWithVerbose_ShowsEveryName()
    {
        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath, "--no-animation", "-v");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("Undefined10: first used");
        result.Output.ShouldContain("Undefined12: first used");
        result.Output.ShouldContain("TF_BUILD: first used");
    }

    [Fact]
    public void Generate_WithAnEnvironmentVariableNamedLikeAProperty_ResultDoesNotChange()
    {
        string? previous = Environment.GetEnvironmentVariable(EnvironmentName);
        Environment.SetEnvironmentVariable(EnvironmentName, "true");
        try
        {
            var host = CliTestHost.WithRealUseCases();
            CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json", "--no-animation");

            result.ExitCode.ShouldBe(0);
            using var document = JsonDocument.Parse(host.RawOutput.Text);
            Gen007(document).GetProperty("details").EnumerateArray()
                .Select(detail => detail.GetString() ?? string.Empty)
                .ShouldContain(detail => detail.StartsWith(EnvironmentName + ":", StringComparison.Ordinal));
            ProjectCountOf(document).ShouldBe(2);
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvironmentName, previous);
        }
    }

    private static JsonElement Gen007(JsonDocument document)
    {
        return document.RootElement.GetProperty("findings").EnumerateArray()
            .Single(candidate => string.Equals(candidate.GetProperty("id").GetString(), "GEN007", StringComparison.Ordinal));
    }

    private static int ProjectCountOf(JsonDocument document)
    {
        return document.RootElement.GetProperty("filters")[0].GetProperty("projectCount").GetInt32();
    }

    private static string ProjectWithUndefinedProperties()
    {
        // The reference's condition reads every U property, so each definition is on the slice and its undefined name is reported.
        string lines = string.Concat(Enumerable.Range(1, UndefinedCount).Select(index =>
            $"    <U{index:D2}>$(Undefined{index:D2})</U{index:D2}>\n"));
        string reads = string.Concat(Enumerable.Range(1, UndefinedCount).Select(index => $"$(U{index:D2})"));
        return "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n" + lines
            + "    <Probe>$(" + EnvironmentName + ")</Probe>\n"
            + "  </PropertyGroup>\n  <ItemGroup>\n"
            + "    <ProjectReference Include=\"../B/B.csproj\" Condition=\"'" + reads + "$(Probe)' == ''\" />\n"
            + "  </ItemGroup>\n</Project>\n";
    }

    private static string Config()
    {
        return """
            {
              "solution": "App.slnx",
              "filters": [
                { "name": "all-apps", "include": [ { "project": "A", "withDependencies": true } ] }
              ]
            }
            """;
    }
}
