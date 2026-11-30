using Shouldly;
using SlnfGen.IntegrationTests.Support;

namespace SlnfGen.IntegrationTests.Checks;

/// <summary>
/// Checks that the parallel reader changes only how fast the files are written, never what they contain.
/// </summary>
internal static class ParallelChecks
{
    /// <summary>
    /// Checks that a run with --parallel 4 writes files whose bytes equal those of the default run, file for file.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void ParallelWritesFilesByteIdenticalToTheDefault(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        CliRun sequential = scenario.GenerateJson();
        Dictionary<string, byte[]> sequentialFiles = scenario.Filters.ReadFiles();
        scenario.Filters.Delete();

        CliRun parallel = scenario.GenerateJson("--parallel", "4");
        Dictionary<string, byte[]> parallelFiles = scenario.Filters.ReadFiles();

        sequential.ExitCode.ShouldBe(ToolExitCodes.Success);
        parallel.ExitCode.ShouldBe(ToolExitCodes.Success);
        sequentialFiles.Count.ShouldBe(StandardFilters.Names.Count);
        parallelFiles.Keys.Order(StringComparer.Ordinal).ShouldBe(sequentialFiles.Keys.Order(StringComparer.Ordinal));
        foreach (string fileName in sequentialFiles.Keys)
        {
            byte[] parallelBytes = parallelFiles[fileName];
            parallelBytes.SequenceEqual(sequentialFiles[fileName])
                .ShouldBeTrue($"{fileName} differs with --parallel 4");
        }
    }
}
