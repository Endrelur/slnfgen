using SlnfGen.Application.Cancellation;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Progress;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Produces every filter of the configuration in order, reporting progress and stopping early when the run is
/// cancelled or a filter cannot be written.
/// </summary>
internal sealed class FilterRunner(FilterGenerator filterGenerator, IProgressReporter progressReporter)
{
    private const string WritingFiltersPhase = "Writing filters";

    /// <summary>
    /// Produces every filter in the configuration.
    /// </summary>
    /// <param name="config">The configuration whose filters are produced.</param>
    /// <param name="graphs">The graph of each solution, with the findings from loading them.</param>
    /// <param name="paths">Resolves where each solution and filter file is.</param>
    /// <param name="writeFiles">True to write the filter files; false for a preview.</param>
    /// <param name="cancellationToken">Stops the run between filters when cancelled.</param>
    /// <returns>The report, or the first failure that stopped the run.</returns>
    public Result<GenerationReport> RunAll(
        SlnfGenConfig config,
        SolutionGraphSet graphs,
        ConfigPathResolver paths,
        bool writeFiles,
        CancellationToken cancellationToken)
    {
        progressReporter.Start(WritingFiltersPhase, config.Filters.Count);
        List<FilterRun> runs = [];
        foreach (FilterSpec filter in config.Filters)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Result.Failure<GenerationReport>(CancellationErrors.Cancelled());
            }

            ProjectGraph graph = graphs.GraphsBySolution[paths.SolutionPathOf(filter)];
            Result<FilterRun> run = filterGenerator.Generate(filter, graph, paths, writeFiles);
            if (!run.TryGetValue(out FilterRun? completedRun))
            {
                run.TryGetError(out Error runError);
                return Result.Failure<GenerationReport>(runError);
            }

            runs.Add(completedRun);
            progressReporter.Advance();
        }

        progressReporter.Complete();
        return Result.Success(GenerationReportFactory.Create(runs, graphs.Findings));
    }
}
