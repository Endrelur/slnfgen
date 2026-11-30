using System.Buffers;

namespace SlnfGen.Domain.Projects;

/// <summary>
/// Holds the project dependency graph and answers closure and cycle questions without per-query allocation of
/// lookup tables.
/// </summary>
/// <remarks>
/// Dependencies are stored in compressed sparse row form: the targets of project <c>id</c> are
/// <c>targets[offsets[id]]</c> up to, but not including, <c>targets[offsets[id + 1]]</c>. Instances are created by
/// <see cref="ProjectGraphBuilder"/> and never change afterwards.
/// </remarks>
public sealed class ProjectGraph
{
    private readonly ProjectPath[] paths;
    private readonly Dictionary<ProjectPath, int> idsByPath;
    private readonly int[] offsets;
    private readonly int[] targets;

    internal ProjectGraph(ProjectPath[] paths, Dictionary<ProjectPath, int> idsByPath, int[] offsets, int[] targets)
    {
        this.paths = paths;
        this.idsByPath = idsByPath;
        this.offsets = offsets;
        this.targets = targets;
    }

    /// <summary>
    /// Gets the number of projects in the graph. Project ids run from zero to this value minus one.
    /// </summary>
    public int Count => paths.Length;

    /// <summary>
    /// Gets the path of a project.
    /// </summary>
    /// <param name="id">A project id from this graph.</param>
    /// <returns>The normalised path of the project.</returns>
    public ProjectPath PathOf(int id)
    {
        return paths[id];
    }

    /// <summary>
    /// Finds the id of a project from its path.
    /// </summary>
    /// <param name="path">The path to look up, compared ignoring case.</param>
    /// <param name="id">The id of the project when found; zero otherwise.</param>
    /// <returns>True when a project with this path exists.</returns>
    public bool TryGetId(ProjectPath path, out int id)
    {
        return idsByPath.TryGetValue(path, out id);
    }

    /// <summary>
    /// Lists the projects that a project references directly, in ascending id order.
    /// </summary>
    /// <param name="id">A project id from this graph.</param>
    /// <returns>The direct dependencies, without duplicates.</returns>
    public ReadOnlySpan<int> DependenciesOf(int id)
    {
        int start = offsets[id];
        int end = offsets[id + 1];
        return targets.AsSpan(start, end - start);
    }

    /// <summary>
    /// Collects the roots and every project they reach through references.
    /// </summary>
    /// <param name="roots">Project ids to start from. Each id must come from this graph.</param>
    /// <returns>The roots and all their transitive dependencies. Cycles are followed once and terminate.</returns>
    public ProjectSet Closure(ReadOnlySpan<int> roots)
    {
        ProjectSet closure = new(capacity: Count);
        int[] pending = ArrayPool<int>.Shared.Rent(Count);
        try
        {
            int pendingCount = 0;
            foreach (int root in roots)
            {
                pendingCount = AddIfNew(closure, pending, pendingCount, projectId: root);
            }

            while (pendingCount > 0)
            {
                pendingCount--;
                int current = pending[pendingCount];
                foreach (int dependency in DependenciesOf(current))
                {
                    pendingCount = AddIfNew(closure, pending, pendingCount, projectId: dependency);
                }
            }

            return closure;
        }
        finally
        {
            ArrayPool<int>.Shared.Return(pending);
        }
    }

    /// <summary>
    /// Finds the groups of projects that reference each other in a loop, including projects that reference
    /// themselves.
    /// </summary>
    /// <returns>Each cycle as ascending project ids. Cycles are ordered by their smallest id.</returns>
    public IReadOnlyList<IReadOnlyList<int>> FindCycles()
    {
        CycleFinder finder = new(graph: this);
        return finder.Find();
    }

    private static int AddIfNew(ProjectSet closure, int[] pending, int pendingCount, int projectId)
    {
        if (closure.Contains(projectId))
        {
            return pendingCount;
        }

        closure.Add(projectId);
        pending[pendingCount] = projectId;
        return pendingCount + 1;
    }
}
