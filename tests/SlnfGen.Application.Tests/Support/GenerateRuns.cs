using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Runs the generate use case of a bench and reads what the run wrote, so that tests state the expected result.
/// </summary>
internal static class GenerateRuns
{
    /// <summary>
    /// Runs the use case of a bench with a request, and asserts that it succeeded.
    /// </summary>
    /// <param name="bench">The bench that holds the substitutes.</param>
    /// <param name="request">The request; the default request when null.</param>
    /// <returns>The report.</returns>
    public static GenerationReport Execute(GenerateTestBench bench, GenerateRequest? request = null)
    {
        GenerateRequest effectiveRequest = request ?? TestConfig.Request();
        return ResultAssertions.ValueOf(bench.CreateUseCase().Execute(effectiveRequest, CancellationToken.None));
    }

    /// <summary>
    /// Runs the use case of a bench without asserting the outcome, for tests that expect a failure.
    /// </summary>
    /// <param name="bench">The bench that holds the substitutes.</param>
    /// <param name="request">The request; the default request when null.</param>
    /// <param name="cancellationToken">The token to pass; none when null.</param>
    /// <returns>The result of the run.</returns>
    public static Result<GenerationReport> Attempt(
        GenerateTestBench bench,
        GenerateRequest? request = null,
        CancellationToken? cancellationToken = null)
    {
        GenerateRequest effectiveRequest = request ?? TestConfig.Request();
        CancellationToken effectiveToken = cancellationToken ?? CancellationToken.None;
        return bench.CreateUseCase().Execute(effectiveRequest, effectiveToken);
    }

    /// <summary>
    /// Counts the filter files the run wrote.
    /// </summary>
    /// <param name="bench">The bench that recorded the writes.</param>
    /// <returns>The number of write calls.</returns>
    public static int WriteCount(GenerateTestBench bench)
    {
        return bench.Files.Writes.Count;
    }

    /// <summary>
    /// Gets the path of the only filter file the run wrote.
    /// </summary>
    /// <param name="bench">The bench that recorded the writes.</param>
    /// <returns>The path of the written file.</returns>
    public static string WrittenPath(GenerateTestBench bench)
    {
        return bench.Files.Writes.Single().Path;
    }

    /// <summary>
    /// Gets the solution path stored in the only filter file the run wrote.
    /// </summary>
    /// <param name="bench">The bench that recorded the writes.</param>
    /// <returns>The solution path as the file stores it.</returns>
    public static string WrittenSolutionPath(GenerateTestBench bench)
    {
        return bench.Files.Writes.Single().Filter.SolutionPath;
    }

    /// <summary>
    /// Gets the projects stored in the only filter file the run wrote.
    /// </summary>
    /// <param name="bench">The bench that recorded the writes.</param>
    /// <returns>The project paths in filter order.</returns>
    public static string[] WrittenProjects(GenerateTestBench bench)
    {
        return GenerateScenario.ProjectPaths(bench.Files.Writes.Single().Filter);
    }
}
