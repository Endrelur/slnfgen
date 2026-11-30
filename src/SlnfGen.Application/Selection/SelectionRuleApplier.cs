using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Selection;

/// <summary>
/// Turns a list of selection rules into the set of projects they select, adding dependency closures where a rule asks
/// for them.
/// </summary>
internal sealed class SelectionRuleApplier(ProjectGraph graph)
{
    /// <summary>
    /// Applies every rule in a list to the graph.
    /// </summary>
    /// <param name="rules">The rules to apply, in the order they were written.</param>
    /// <returns>The selected projects and the rules that matched nothing.</returns>
    public RuleApplication Apply(IReadOnlyList<SelectionRule> rules)
    {
        ProjectSet selected = new(graph.Count);
        List<SelectionRule> unmatchedRules = [];
        foreach (SelectionRule rule in rules)
        {
            ProjectSet matched = MatchProjects(rule.Pattern);
            if (matched.IsEmpty)
            {
                unmatchedRules.Add(rule);
                continue;
            }

            if (rule.WithDependencies)
            {
                ProjectSet dependencies = graph.Closure(matched.ToArray());
                matched.UnionWith(dependencies);
            }

            selected.UnionWith(matched);
        }

        return new RuleApplication(Projects: selected, UnmatchedRules: unmatchedRules);
    }

    private ProjectSet MatchProjects(string pattern)
    {
        ProjectPatternMatcher matcher = new(pattern);
        ProjectSet matched = new(graph.Count);
        for (int projectId = 0; projectId < graph.Count; projectId++)
        {
            if (matcher.Matches(graph.PathOf(projectId)))
            {
                matched.Add(projectId);
            }
        }

        return matched;
    }
}
