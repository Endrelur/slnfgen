using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Reads solution graphs in tests by solution path or project path, so that assertions name projects and not ids.
/// </summary>
internal static class GraphQueries
{
    /// <summary>
    /// Gets the graph of one solution.
    /// </summary>
    /// <param name="graphs">The loaded graphs.</param>
    /// <param name="solutionPath">The full path of the solution.</param>
    /// <returns>The graph of that solution.</returns>
    public static ProjectGraph GraphOf(SolutionGraphSet graphs, string solutionPath)
    {
        return graphs.GraphsBySolution[ProjectPath.From(solutionPath)];
    }

    /// <summary>
    /// Finds the id of a project in a graph.
    /// </summary>
    /// <param name="graph">The graph to search.</param>
    /// <param name="projectPath">The project path, relative to the solution folder.</param>
    /// <returns>The id of the project.</returns>
    public static int IdOf(ProjectGraph graph, string projectPath)
    {
        bool found = graph.TryGetId(ProjectPath.From(projectPath), out int projectId);
        found.ShouldBeTrue();
        return projectId;
    }

    /// <summary>
    /// Describes every edge and finding of a set of graphs as text, so that two sets compare with one assertion.
    /// </summary>
    /// <param name="graphs">The graphs to describe.</param>
    /// <returns>One line per project and per finding.</returns>
    public static string[] Describe(SolutionGraphSet graphs)
    {
        List<string> lines = [];
        foreach (KeyValuePair<ProjectPath, ProjectGraph> entry in graphs.GraphsBySolution)
        {
            for (int projectId = 0; projectId < entry.Value.Count; projectId++)
            {
                string dependencies = string.Join(",", entry.Value.DependenciesOf(projectId).ToArray());
                lines.Add($"{entry.Key} {entry.Value.PathOf(projectId)} -> [{dependencies}]");
            }
        }

        lines.AddRange(graphs.Findings.Select(finding => $"{finding.Id} {finding.Message}"));
        return lines.ToArray();
    }
}
