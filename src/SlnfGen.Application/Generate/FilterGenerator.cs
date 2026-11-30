using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Produces one filter: selects its projects and composes the filter content, then hands the content to the persister.
/// </summary>
internal sealed class FilterGenerator(ISelectionResolver selectionResolver, FilterPersister persister)
{
    /// <summary>
    /// Generates one filter from the graph of its solution.
    /// </summary>
    /// <param name="filter">The filter to generate.</param>
    /// <param name="graph">The graph of the solution the filter uses.</param>
    /// <param name="paths">Resolves where the solution and the filter file are.</param>
    /// <param name="writeFile">True to write the filter file; false for a preview that only computes the diff.</param>
    /// <returns>The run of the filter, or the failure of selection or of the write.</returns>
    public Result<FilterRun> Generate(FilterSpec filter, ProjectGraph graph, ConfigPathResolver paths, bool writeFile)
    {
        return selectionResolver.Resolve(filter, graph)
            .Bind(selection => PersistSelection(filter, graph, selection, paths, writeFile));
    }

    private Result<FilterRun> PersistSelection(
        FilterSpec filter,
        ProjectGraph graph,
        SelectionResult selection,
        ConfigPathResolver paths,
        bool writeFile)
    {
        SolutionFilter generated = SolutionFilterComposer.Compose(graph, selection, paths.SolutionPathInFilter(filter));
        return persister.Persist(filter, paths.OutputPathOf(filter), generated, selection.Findings, writeFile);
    }
}
