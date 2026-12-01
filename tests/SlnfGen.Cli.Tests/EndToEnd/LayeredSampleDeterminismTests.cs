using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that the sixty-project layered sample writes the same bytes whether the project files are read on one thread, with
/// four workers, or with the processor count, so that the parallel flag never changes a filter.
/// </summary>
public sealed class LayeredSampleDeterminismTests : IDisposable
{
    private const string LayeredConfig = """
        {
          "solution": "Platform.slnx",
          "filters": [
            { "name": "everything", "include": [] },
            { "name": "api-closure", "include": [ { "project": "Api01", "withDependencies": true } ] },
            { "name": "core-only", "include": [ { "project": "src/Core/**", "withDependencies": false } ] }
          ]
        }
        """;

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes the layered sample and its configuration into a fresh folder.
    /// </summary>
    public LayeredSampleDeterminismTests()
    {
        repository = new SampleRepositoryBuilder(folder).WriteLayeredSample("Platform.slnx");
        repository.WriteConfig(LayeredConfig);
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void GenerateWithParallelFour_WritesTheSameBytesAsTheSequentialRun()
    {
        Dictionary<string, byte[]> sequential = GenerateAndReadFilters();

        Dictionary<string, byte[]> parallel = GenerateAndReadFilters("--parallel", "4");

        AssertIdentical(parallel, sequential);
    }

    [Fact]
    public void GenerateWithParallelAndNoNumber_WritesTheSameBytesAsTheSequentialRun()
    {
        Dictionary<string, byte[]> sequential = GenerateAndReadFilters();

        Dictionary<string, byte[]> parallel = GenerateAndReadFilters("--parallel");

        AssertIdentical(parallel, sequential);
    }

    [Fact]
    public void GenerateOnTheLayeredSample_WritesEachFilterWithTheClosureItDescribes()
    {
        GenerateAndReadFilters();

        int layerCount = SampleRepositoryBuilder.LayerNames.Length;
        ProjectsIn("everything.slnf").Length.ShouldBe(layerCount * SampleRepositoryBuilder.ProjectsPerLayer);
        ProjectsIn("api-closure.slnf").ShouldBe(
        [
            "src\\Api\\Api01\\Api01.csproj",
            "src\\Core\\Core01\\Core01.csproj",
            "src\\Core\\Core02\\Core02.csproj",
            "src\\Core\\Core03\\Core03.csproj",
            "src\\Services\\Services01\\Services01.csproj",
            "src\\Services\\Services02\\Services02.csproj",
        ]);
        ProjectsIn("core-only.slnf").Length.ShouldBe(SampleRepositoryBuilder.ProjectsPerLayer);
    }

    private static void AssertIdentical(Dictionary<string, byte[]> actual, Dictionary<string, byte[]> expected)
    {
        actual.Keys.Order(StringComparer.Ordinal).ShouldBe(expected.Keys.Order(StringComparer.Ordinal));
        foreach (string fileName in expected.Keys)
        {
            actual[fileName].ShouldBe(expected[fileName], $"{fileName} must be byte-identical");
        }
    }

    private Dictionary<string, byte[]> GenerateAndReadFilters(params string[] extraArguments)
    {
        repository.DeleteFilters();
        string[] arguments = ["generate", repository.ConfigPath, .. extraArguments];
        CliRunResult result = CliTestHost.WithRealUseCases().Run(arguments);
        result.ExitCode.ShouldBe(0);

        return Directory.EnumerateFiles(folder.FullPath, "*.slnf")
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToDictionary(fileName => fileName, repository.ReadBytes, StringComparer.Ordinal);
    }

    private string[] ProjectsIn(string fileName)
    {
        return FilterFileJson.ProjectsOf(repository.ReadText(fileName));
    }
}
