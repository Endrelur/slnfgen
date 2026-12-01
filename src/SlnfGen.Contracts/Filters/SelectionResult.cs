using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Contracts.Filters;

/// <summary>
/// The projects that one filter selects, with the warnings found while selecting them.
/// </summary>
/// <param name="Projects">The selected project ids in the graph the selection was made on.</param>
/// <param name="Findings">Problems found during selection, such as a pattern that matched nothing.</param>
public sealed record SelectionResult(ProjectSet Projects, IReadOnlyList<Finding> Findings);
