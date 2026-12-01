using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks the diff that a changed configuration shows on the layered sample: the projects a filter adds and removes are
/// listed in the text and in the JSON output, and a dry run leaves the file on disk as it was.
/// </summary>
public sealed class LayeredSampleDiffTests : IDisposable
{
    private const string FilterName = "api-closure";
    private const string FileName = FilterName + ".slnf";

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes the layered sample and a filter that starts from Api01.
    /// </summary>
    public LayeredSampleDiffTests()
    {
        repository = new SampleRepositoryBuilder(folder).WriteLayeredSample("Platform.slnx");
        repository.WriteConfig(ClosureConfig("Api01"));
        CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath).ExitCode.ShouldBe(0);
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Diff_AfterTheIncludeChanges_ShowsTheProjectsAddedAndRemoved()
    {
        repository.WriteConfig(ClosureConfig("Api02"));

        CliRunResult result = CliTestHost.WithRealUseCases()
            .Run("generate", repository.ConfigPath, "--diff", "--dry-run");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("  + src/Api/Api02/Api02.csproj");
        result.Output.ShouldContain("  + src/Core/Core04/Core04.csproj");
        result.Output.ShouldContain("  + src/Services/Services03/Services03.csproj");
        result.Output.ShouldContain("  - src/Api/Api01/Api01.csproj");
        result.Output.ShouldContain("  - src/Core/Core01/Core01.csproj");
        result.Output.ShouldContain("  - src/Services/Services01/Services01.csproj");
    }

    [Fact]
    public void DiffJson_AfterTheIncludeChanges_ListsTheSameAddedAndRemovedProjects()
    {
        repository.WriteConfig(ClosureConfig("Api02"));
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", repository.ConfigPath, "--diff", "--dry-run", "--format", "json");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        JsonElement filter = document.RootElement.GetProperty("filters")[0];
        filter.GetProperty("name").GetString().ShouldBe(FilterName);
        filter.GetProperty("change").GetString().ShouldBe("changed");
        FilterFileJson.StringsOf(filter, "added").ShouldBe(
        [
            "src/Api/Api02/Api02.csproj",
            "src/Core/Core04/Core04.csproj",
            "src/Services/Services03/Services03.csproj",
        ]);
        FilterFileJson.StringsOf(filter, "removed").ShouldBe(
        [
            "src/Api/Api01/Api01.csproj",
            "src/Core/Core01/Core01.csproj",
            "src/Services/Services01/Services01.csproj",
        ]);
    }

    [Fact]
    public void DiffWithDryRun_LeavesTheFileOnDiskAsItWas()
    {
        string before = repository.ReadText(FileName);
        repository.WriteConfig(ClosureConfig("Api02"));

        CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath, "--diff", "--dry-run");

        repository.ReadText(FileName).ShouldBe(before);
    }

    private static string ClosureConfig(string includedProject)
    {
        return $$"""
            {
              "solution": "Platform.slnx",
              "filters": [
                {
                  "name": "{{FilterName}}",
                  "include": [ { "project": "{{includedProject}}", "withDependencies": true } ]
                }
              ]
            }
            """;
    }
}
