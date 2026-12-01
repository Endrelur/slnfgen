using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// Builds the graph inputs that the graph benchmarks start from: a filled builder and the project with the largest closure.
/// </summary>
internal static class GraphFixtures
{
    /// <summary>
    /// Fills a graph builder with the projects and the resolved references of a solution, in the same order a run uses.
    /// </summary>
    /// <param name="solution">The solution snapshot whose projects and reads are copied.</param>
    /// <returns>The builder, ready to build the graph.</returns>
    public static ProjectGraphBuilder FillBuilder(LoadedSolution solution)
    {
        var builder = new ProjectGraphBuilder();
        Dictionary<ProjectPath, int> idsByPath = [];
        foreach (ProjectPath project in solution.Model.Projects)
        {
            Result<int> added = builder.AddProject(project);
            added.TryGetValue(out int projectId);
            idsByPath.Add(project, projectId);
        }

        for (int sourceId = 0; sourceId < solution.Reads.Count; sourceId++)
        {
            if (!solution.Reads[sourceId].TryGetValue(out ProjectReferences? references))
            {
                continue;
            }

            foreach (ProjectPath target in references.Resolved)
            {
                if (idsByPath.TryGetValue(target, out int targetId))
                {
                    builder.AddDependency(source: sourceId, target: targetId);
                }
            }
        }

        return builder;
    }

    /// <summary>
    /// Finds the project whose closure holds the most projects.
    /// </summary>
    /// <param name="graph">The graph to search.</param>
    /// <returns>The id of that project.</returns>
    public static int LargestClosureRoot(ProjectGraph graph)
    {
        int bestRoot = 0;
        int bestSize = -1;
        for (int projectId = 0; projectId < graph.Count; projectId++)
        {
            int size = graph.Closure([projectId]).Count;
            if (size > bestSize)
            {
                bestSize = size;
                bestRoot = projectId;
            }
        }

        return bestRoot;
    }
}
