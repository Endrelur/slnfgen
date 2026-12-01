using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Produces one filter: selects its projects, composes the filter content and hands the content to the persister.
/// </summary>
internal sealed class FilterGenerator(
    ISelectionResolver selectionResolver,
    IFilterStore filterStore,
    IFilterDiffer filterDiffer)
{
    private readonly FilterPersister persister = new(filterStore, filterDiffer);

    /// <summary>
    /// Generates one filter from the graph of its solution.
    /// </summary>
    /// <param name="filter">The filter to generate.</param>
    /// <param name="graphs">The graph of each solution in the run; the filter's own solution is looked up in it.</param>
    /// <param name="paths">Resolves where the solution and the filter file are.</param>
    /// <param name="writeMode">Whether the filter file is written, or only compared with disk.</param>
    /// <returns>The run of the filter, or the failure of selection or of the write.</returns>
    public Result<FilterRun> Generate(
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
        SolutionFilter generated = SolutionFilterComposer.Compose(graph, selection, paths.SolutionPathInFilter(filter));
        return persister.Persist(filter, paths.OutputPathOf(filter), generated, selection.Findings, writeMode);
    }
}
