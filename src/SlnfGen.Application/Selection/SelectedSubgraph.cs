using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Selection;

/// <summary>
/// The graph of the selected projects alone, so that cycles can be judged on what the filter actually lists. Keeps the
/// mapping back to the ids of the full graph.
/// </summary>
/// <param name="Graph">The graph whose projects are the selected projects.</param>
/// <param name="OriginalIds">For each id in <paramref name="Graph"/>, the same project's id in the full graph.</param>
internal sealed record SelectedSubgraph(ProjectGraph Graph, IReadOnlyList<int> OriginalIds)
{
    /// <summary>
    /// Builds the subgraph of the selected projects and the references between them.
    /// </summary>
    /// <param name="graph">The full graph.</param>
    /// <param name="selected">The projects to keep.</param>
    /// <returns>The subgraph, or a failure when the builder rejects a project or reference.</returns>
    public static Result<SelectedSubgraph> Create(ProjectGraph graph, ProjectSet selected)
    {
        int[] selectedIds = selected.ToArray();
        ProjectGraphBuilder builder = new();
        int[] originalIds = new int[selectedIds.Length];
        Dictionary<int, int> subgraphIdByOriginal = [];

        foreach (int originalId in selectedIds)
        {
            Result<int> added = builder.AddProject(graph.PathOf(originalId));
            if (added.TryGetError(out Error addError))
            {
                return Result.Failure<SelectedSubgraph>(addError);
            }

            added.TryGetValue(out int subgraphId);
            originalIds[subgraphId] = originalId;
            subgraphIdByOriginal.Add(originalId, subgraphId);
        }

        foreach (int sourceId in selectedIds)
        {
            foreach (int targetId in graph.DependenciesOf(sourceId))
            {
                if (!selected.Contains(targetId))
                {
                    continue;
                }

                Result connected = builder.AddDependency(
                    source: subgraphIdByOriginal[sourceId],
                    target: subgraphIdByOriginal[targetId]);
                if (connected.TryGetError(out Error connectError))
                {
                    return Result.Failure<SelectedSubgraph>(connectError);
                }
            }
        }

        return Result.Success(new SelectedSubgraph(Graph: builder.Build(), OriginalIds: originalIds));
    }
}
