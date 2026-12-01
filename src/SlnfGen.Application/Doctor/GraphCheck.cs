using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Reports the dependency graph problems of each solution, such as references outside it, cycles and duplicate project
/// names.
/// </summary>
internal sealed class GraphCheck : IDoctorCheck
{
    /// <summary>
    /// The identifier of the graph findings that this check raises itself.
    /// </summary>
    public const string FindingId = "DOC030";

    /// <summary>
    /// Reports the graph findings of every solution.
    /// </summary>
    /// <param name="context">The loaded context, whose graphs this check reads.</param>
    /// <returns>The findings from loading each graph, the cycles and duplicate names found, or one informational
    /// finding per solution whose graph has none of these problems.</returns>
    public IReadOnlyList<Finding> Run(DoctorContext context)
    {
        List<Finding> findings = [];
        foreach (DoctorSolution solution in context.Solutions)
        {
            findings.AddRange(CheckSolution(solution));
        }

        return findings;
    }

    private static List<Finding> CheckSolution(DoctorSolution solution)
    {
        List<Finding> findings = [.. solution.LoadFindings];
        if (solution.Graph is null)
        {
            return findings;
        }

        findings.AddRange(CycleFindings(solution.Graph));
        findings.AddRange(DuplicateNameFindings(solution.Graph));
        if (findings.Count == 0)
        {
            findings.Add(Complete(solution.SolutionPath));
        }

        return findings;
    }

    private static IEnumerable<Finding> CycleFindings(ProjectGraph graph)
    {
        foreach (IReadOnlyList<int> cycle in graph.FindCycles())
        {
            string names = JoinQuoted(cycle.Select(graph.PathOf));
            yield return new Finding(
                Id: FindingId,
                Severity: Severity.Warning,
                Message: $"References form a cycle between {names}.",
                Hint: "Remove one of the references in the cycle to break it.");
        }
    }

    private static IEnumerable<Finding> DuplicateNameFindings(ProjectGraph graph)
    {
        Dictionary<string, List<ProjectPath>> pathsByName = GroupByName(graph);
        foreach (KeyValuePair<string, List<ProjectPath>> group in pathsByName)
        {
            if (group.Value.Count > 1)
            {
                yield return DuplicateName(group.Key, group.Value);
            }
        }
    }

    private static Dictionary<string, List<ProjectPath>> GroupByName(ProjectGraph graph)
    {
        Dictionary<string, List<ProjectPath>> pathsByName = new(StringComparer.OrdinalIgnoreCase);
        for (int projectId = 0; projectId < graph.Count; projectId++)
        {
            ProjectPath path = graph.PathOf(projectId);
            string name = path.NameWithoutExtension;
            if (!pathsByName.TryGetValue(name, out List<ProjectPath>? pathsWithName))
            {
                pathsWithName = [];
                pathsByName.Add(name, pathsWithName);
            }

            pathsWithName.Add(path);
        }

        return pathsByName;
    }

    private static Finding DuplicateName(string name, List<ProjectPath> paths)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Warning,
            Message: $"Projects {JoinQuoted(paths)} share the name '{name}'.",
            Hint: "A name pattern matches every project with that name. Rename one project, or match it by path.");
    }

    private static Finding Complete(string solutionPath)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Info,
            Message: $"The dependency graph of '{solutionPath}' is complete, acyclic and has unique project names.");
    }

    private static string JoinQuoted(IEnumerable<ProjectPath> paths)
    {
        return string.Join(", ", paths.Select(path => $"'{path}'"));
    }
}
