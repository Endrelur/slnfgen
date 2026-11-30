using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Builds the solution filter that a selection describes, listing the selected projects by their paths in the solution.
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
