using SlnfGen.Application.Cancellation;
using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Progress;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Produces the filters of a configuration in order, reporting progress, and stops the run early when it is cancelled
/// or a filter cannot be written.
/// </summary>
internal sealed class FilterRunner(FilterGenerator filterGenerator, IProgressReporter progressReporter)
{

    /// <summary>
    /// Produces every filter in the configuration, in configuration order.
    /// </summary>
    /// <param name="config">The configuration whose filters are produced.</param>
    /// <param name="graphs">The graph of each solution, with the findings from loading them.</param>
    /// <param name="paths">Resolves where each solution and filter file is.</param>
    /// <param name="writeMode">Whether the filter files are written or only previewed.</param>
    /// <param name="cancellationToken">Stops the run between filters when cancelled.</param>
    /// <returns>The report, or the first failure that stopped the run.</returns>
    public Result<GenerationReport> RunAll(
        SlnfGenConfig config,
        SolutionGraphSet graphs,
        ConfigPathResolver paths,
        WriteMode writeMode,
        CancellationToken cancellationToken)
    {
        progressReporter.Start(phase: "Writing filters", total: config.Filters.Count);
        List<FilterRun> runs = [];
        foreach (FilterSpec filter in config.Filters)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Result.Failure<GenerationReport>(CancellationErrors.Cancelled());
            }

            Result<FilterRun> run = filterGenerator.Generate(filter, graphs, paths, writeMode);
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
