using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Selection;

/// <summary>
/// Describes the problems a selection can have, so that the resolver only decides what is selected and this class
/// explains what the user should look at.
/// </summary>
internal sealed class SelectionDiagnostics(ProjectGraph graph)
{
    public const string UnmatchedRuleId = "SEL001";
    public const string ExcludedReferenceId = "SEL002";
    private const string CycleId = "SEL003";

    /// <summary>
    /// Reports every rule whose pattern matched no project.
    /// </summary>
    /// <param name="filterName">The name of the filter the rules belong to.</param>
    /// <param name="ruleListName">Whether the rules are include or exclude rules, as the user wrote them.</param>
    /// <param name="unmatchedRules">The rules that matched nothing.</param>
    /// <returns>One warning per unmatched rule.</returns>
    public static IReadOnlyList<Finding> UnmatchedRules(
        string filterName,
        string ruleListName,
        IReadOnlyList<SelectionRule> unmatchedRules)
    {
        return unmatchedRules
            .Select(rule => UnmatchedRule(filterName, ruleListName, rule))
            .ToList();
    }

    /// <summary>
    /// Reports every selected project that references a project the exclude rules removed.
    /// </summary>
    /// <param name="filterName">The name of the filter the projects belong to.</param>
    /// <param name="selected">The projects the filter lists.</param>
    /// <param name="removed">The projects the exclude rules removed.</param>
    /// <returns>One warning per reference from a selected project to a removed project.</returns>
    public IReadOnlyList<Finding> ExcludedReferences(string filterName, ProjectSet selected, ProjectSet removed)
    {
        List<Finding> findings = [];
        foreach (int sourceId in selected.ToArray())
        {
            foreach (int targetId in graph.DependenciesOf(sourceId))
            {
                if (removed.Contains(targetId))
                {
                    findings.Add(ExcludedReference(filterName: filterName, sourceId: sourceId, targetId: targetId));
                }
            }
        }

        return findings;
    }

    /// <summary>
    /// Finds the reference cycles that exist among the selected projects alone.
    /// </summary>
    /// <param name="filterName">The name of the filter the projects belong to, so that the warning says where it was found.</param>
    /// <param name="selected">The projects the filter lists.</param>
    /// <returns>One warning per cycle, or a failure when the selected projects cannot be arranged as a graph.</returns>
    public Result<IReadOnlyList<Finding>> CyclesAmong(string filterName, ProjectSet selected)
    {
        return SelectedSubgraph.Create(graph, selected).Map<IReadOnlyList<Finding>>(subgraph =>
            CycleFindings(filterName, subgraph));
    }

    private static Finding UnmatchedRule(string filterName, string ruleListName, SelectionRule rule)
    {
        return new Finding(
            Id: UnmatchedRuleId,
            Severity: Severity.Warning,
            Message: $"Filter '{filterName}' has an {ruleListName} pattern '{rule.Pattern}' that matches no project.",
            Hint: "Names match file names without the extension. Paths use forward slashes, relative to the solution.");
    }

    private Finding ExcludedReference(string filterName, int sourceId, int targetId)
    {
        string source = graph.PathOf(sourceId).Value;
        string target = graph.PathOf(targetId).Value;
        return new Finding(
            Id: ExcludedReferenceId,
            Severity: Severity.Warning,
            Message: $"Project '{source}' references '{target}', which filter '{filterName}' excludes.",
            Hint: $"The filter may not build. Exclude '{source}' too, or stop excluding '{target}'.");
    }

    private List<Finding> CycleFindings(string filterName, SelectedSubgraph subgraph)
    {
        IReadOnlyList<IReadOnlyList<int>> cycles = subgraph.Graph.FindCycles();
        return cycles
            .Select(cycle => CycleFinding(filterName, cycle.Select(subgraphId => subgraph.OriginalIds[subgraphId]).ToArray()))
            .ToList();
    }

    private Finding CycleFinding(string filterName, int[] memberIds)
    {
        string names = string.Join(", ", memberIds.Select(memberId => $"'{graph.PathOf(memberId).Value}'"));
        return new Finding(
            Id: CycleId,
            Severity: Severity.Warning,
            Message: $"Filter '{filterName}' selects projects {names} that reference each other in a cycle.",
            Hint: "Remove one of the references in the cycle to break it.");
    }
}
