using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Filters;

/// <summary>
/// Decides which projects a filter selects from the dependency graph.
/// </summary>
public interface ISelectionResolver
{
    /// <summary>
    /// Applies the include and exclude rules of a filter to the graph.
    /// </summary>
    /// <param name="filter">The filter whose rules are applied.</param>
    /// <param name="graph">The graph of the solution the filter uses.</param>
    /// <returns>The selected projects and findings, or a failure when a rule cannot be applied.</returns>
    Result<SelectionResult> Resolve(FilterSpec filter, ProjectGraph graph);
}
