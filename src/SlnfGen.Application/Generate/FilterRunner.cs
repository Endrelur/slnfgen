using SlnfGen.Application.Cancellation;
using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Progress;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Produces the filters of a configuration in order: selects each filter's projects, composes its content, persists it,
/// reports progress, and stops the run early when it is cancelled or a filter cannot be written.
/// </summary>
internal sealed class FilterRunner(
    ISelectionResolver selectionResolver,
    IFilterStore filterStore,
    IFilterDiffer filterDiffer,
    IProgressReporter progressReporter)
{
    private readonly FilterPersister persister = new(filterStore, filterDiffer);

    /// <summary>
    /// Produces every filter in the configuration, in configuration order.
    /// </summary>
    /// <param name="config">The configuration whose filters are produced.</param>
    /// <param name="graphs">The graph of each solution, with the findings from loading them.</param>
    /// <param name="paths">Resolves where each solution and filter file is.</param>
    /// <param name="writeMode">Whether the filter files are written or only previewed.</param>
    /// <param name="cancellationToken">Stops the run between filters when cancelled.</param>
    /// <returns>What each filter produced, in configuration order, or the first failure that stopped the run.</returns>
    public Result<IReadOnlyList<FilterRun>> RunAll(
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
                return Result.Failure<IReadOnlyList<FilterRun>>(CancellationErrors.Cancelled());
            }

            Result<FilterRun> run = Generate(filter, graphs, paths, writeMode);
            if (!run.TryGetValue(out FilterRun? completedRun))
            {
                run.TryGetError(out Error runError);
                return Result.Failure<IReadOnlyList<FilterRun>>(runError);
            }

            runs.Add(completedRun);
            progressReporter.Advance();
        }

        progressReporter.Complete();
        return Result.Success<IReadOnlyList<FilterRun>>(runs);
    }

    private Result<FilterRun> Generate(
        FilterSpec filter,
        SolutionGraphSet graphs,
        ConfigPathResolver paths,
        WriteMode writeMode)
    {
        ProjectGraph graph = graphs.GraphsBySolution[paths.SolutionPathOf(filter)];
        return selectionResolver.Resolve(filter, graph)
            .Bind(selection => PersistSelection(filter, graph, selection, paths, writeMode));
    }

    private Result<FilterRun> PersistSelection(
        FilterSpec filter,
        ProjectGraph graph,
        SelectionResult selection,
        ConfigPathResolver paths,
        WriteMode writeMode)
    {
        SolutionFilter generated = Compose(graph, selection, paths.SolutionPathInFilter(filter));
        return persister.Persist(filter, paths.OutputPathOf(filter), generated, selection.Findings, writeMode);
    }

    /// <summary>
    /// Composes the filter content for one selection.
    /// </summary>
    /// <param name="graph">The graph the selection was made on.</param>
    /// <param name="selection">The selected projects.</param>
    /// <param name="solutionPath">The solution path as the filter file stores it.</param>
    /// <returns>The filter with its projects sorted and without duplicates.</returns>
    private static SolutionFilter Compose(ProjectGraph graph, SelectionResult selection, string solutionPath)
    {
        int[] selectedIds = selection.Projects.ToArray();
        var selectedPaths = selectedIds.Select(graph.PathOf).ToList();
        return SolutionFilter.Create(solutionPath: solutionPath, projects: selectedPaths);
    }
}
