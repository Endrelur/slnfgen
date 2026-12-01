using SlnfGen.Application.Findings;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Selection;

/// <summary>
/// Decides which projects a filter lists: the include rules select a starting set, and the exclude rules remove from
/// it, so that exclusion always wins.
/// </summary>
internal sealed class SelectionResolver : ISelectionResolver
{
    private const string IncludeListName = "include";
    private const string ExcludeListName = "exclude";
    private const string SummaryHint = "Narrow the rules of this filter to see the rest. slnfgen doctor applies the same cap.";

    /// <summary>
    /// Applies the include and exclude rules of a filter to the graph.
    /// </summary>
    /// <param name="filter">The filter whose rules are applied.</param>
    /// <param name="graph">The graph of the solution the filter uses.</param>
    /// <returns>The selected projects and rule findings, or a failure when a rule cannot be applied.</returns>
    public Result<SelectionResult> Resolve(FilterSpec filter, ProjectGraph graph)
    {
        SelectionRuleApplier applier = new(graph);
        RuleApplication included = applier.Apply(filter.Include);
        RuleApplication excluded = applier.Apply(filter.Exclude);

        ProjectSet selected = StartingSet(filter, graph, included);
        selected.ExceptWith(excluded.Projects);

        SelectionDiagnostics diagnostics = new(graph);
        List<Finding> findings = [];
        findings.AddRange(SelectionDiagnostics.UnmatchedRules(
            filterName: filter.Name,
            ruleListName: IncludeListName,
            unmatchedRules: included.UnmatchedRules));
        findings.AddRange(SelectionDiagnostics.UnmatchedRules(
            filterName: filter.Name,
            ruleListName: ExcludeListName,
            unmatchedRules: excluded.UnmatchedRules));
        findings.AddRange(diagnostics.ExcludedReferences(filter.Name, selected, excluded.Projects));

        Result<IReadOnlyList<Finding>> cycles = diagnostics.CyclesAmong(filter.Name, selected);
        return cycles.Map(cycleFindings => WithCappedFindings(filter.Name, selected, findings, cycleFindings));
    }

    private static SelectionResult WithCappedFindings(
        string filterName,
        ProjectSet selected,
        IReadOnlyList<Finding> findings,
        IReadOnlyList<Finding> cycleFindings)
    {
        List<Finding> allFindings = [.. findings, .. cycleFindings];
        IReadOnlyList<Finding> capped = FindingCap.Limit(
            findings: allFindings,
            limit: FindingCap.SelectionLimit,
            scope: $"filter '{filterName}'",
            summaryHint: SummaryHint);
        return new SelectionResult(Projects: selected, Findings: capped);
    }

    private static ProjectSet StartingSet(FilterSpec filter, ProjectGraph graph, RuleApplication included)
    {
        if (filter.Include.Count > 0)
        {
            return included.Projects;
        }

        return AllProjects(graph);
    }

    private static ProjectSet AllProjects(ProjectGraph graph)
    {
        ProjectSet all = new(graph.Count);
        for (int projectId = 0; projectId < graph.Count; projectId++)
        {
            all.Add(projectId);
        }

        return all;
    }
}
