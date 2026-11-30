using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Selection;

/// <summary>
/// The projects that one list of rules selects, and the rules that matched no project.
/// </summary>
/// <param name="Projects">The union of the projects matched by every rule, plus dependencies where a rule asks.</param>
/// <param name="UnmatchedRules">The rules whose pattern matched no project, in the order they were written.</param>
internal sealed record RuleApplication(ProjectSet Projects, IReadOnlyList<SelectionRule> UnmatchedRules);
