using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Runs the solution graph loader for a list of solutions, so that loader tests state the solutions and nothing else.
/// </summary>
internal static class SolutionGraphLoading
{
    /// <summary>
    /// Loads the graphs of the given solutions, each named by a filter that uses it.
    /// </summary>
    /// <param name="bench">The bench whose substitutes answer the reads.</param>
    /// <param name="parallelism">The number of project reading workers.</param>
    /// <param name="cancellationToken">Stops the loading when cancelled.</param>
    /// <param name="solutionFullPaths">The full path of each solution.</param>
    /// <returns>The loader's result.</returns>
    public static Result<SolutionGraphSet> Load(
        GenerateTestBench bench,
        int parallelism,
        CancellationToken cancellationToken,
        params string[] solutionFullPaths)
    {
        FilterSpec[] filters = solutionFullPaths
            .Select((path, index) => FilterSpecBuilder.Named($"Filter{index}").ForSolution(path).Build())
            .ToArray();
        SlnfGenConfig config = TestConfig.With(filters);
        var loader = new SolutionGraphLoader(bench.SolutionReader, bench.ProjectReader, bench.Progress, collectEvidence: true);
        return loader.Load(new ConfigPathResolver(config), parallelism, cancellationToken);
    }
}
