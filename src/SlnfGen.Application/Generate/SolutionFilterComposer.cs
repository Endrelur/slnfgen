using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Turns one selection into the content of a filter file.
/// </summary>
internal static class SolutionFilterComposer
{
    /// <summary>
    /// Composes the filter content for one selection.
    /// </summary>
    /// <param name="graph">The graph the selection was made on.</param>
    /// <param name="selection">The selected projects.</param>
    /// <param name="solutionPath">The solution path as the filter file stores it.</param>
    /// <returns>The filter with its projects sorted and without duplicates.</returns>
    public static SolutionFilter Compose(ProjectGraph graph, SelectionResult selection, string solutionPath)
    {
        int[] selectedIds = selection.Projects.ToArray();
        var selectedPaths = selectedIds.Select(graph.PathOf).ToList();
        return SolutionFilter.Create(solutionPath: solutionPath, projects: selectedPaths);
    }
}
